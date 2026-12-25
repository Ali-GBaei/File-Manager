using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CloudVault.Application.Auth.DTOs;
using CloudVault.Application.Dashboard.DTOs;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Folders.DTOs;
using CloudVault.Application.Shares.DTOs;
using CloudVault.Application.Storage;
using CloudVault.Application.Trash.DTOs;
using CloudVault.Application.Trash.Interfaces;
using CloudVault.Domain.Enums;
using CloudVault.Infrastructure.Identity;
using CloudVault.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CloudVault.IntegrationTests.Api;

[Collection(CloudVaultApiCollection.Name)]
public sealed class Phase7EndpointsTests : IAsyncLifetime
{
    private readonly CloudVaultApiFactory _factory;
    private readonly List<Guid> _createdUserIds = [];

    public Phase7EndpointsTests(CloudVaultApiFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_createdUserIds.Count == 0)
        {
            return;
        }

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var shares = await db.FileShares.IgnoreQueryFilters()
            .Where(s => _createdUserIds.Contains(s.OwnerId))
            .ToListAsync();
        db.FileShares.RemoveRange(shares);

        var files = await db.Files.IgnoreQueryFilters()
            .Where(f => _createdUserIds.Contains(f.OwnerId))
            .ToListAsync();
        db.Files.RemoveRange(files);

        var folders = await db.Folders.IgnoreQueryFilters()
            .Where(f => _createdUserIds.Contains(f.OwnerId))
            .ToListAsync();
        db.Folders.RemoveRange(folders);

        await db.SaveChangesAsync();

        foreach (var userId in _createdUserIds)
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is not null)
            {
                await userManager.DeleteAsync(user);
            }
        }
    }

    [Fact]
    public async Task Trash_Sharing_Dashboard_And_BackgroundCleanup_Should_Work_EndToEnd()
    {
        using var clientA = _factory.CreateClient();
        using var clientB = _factory.CreateClient();
        using var anonClient = _factory.CreateClient();

        var userA = await RegisterUserAsync(clientA, "Phase7 Owner");
        await RegisterUserAsync(clientB, "Phase7 Intruder");

        // 1. Create folder + nested file + root file
        var folderRes = await clientA.PostAsJsonAsync("/api/v1/folders", new CreateFolderRequest("Archive"));
        Assert.Equal(HttpStatusCode.Created, folderRes.StatusCode);
        var folder = (await folderRes.Content.ReadFromJsonAsync<FolderDto>())!;

        var pdfBytes = "%PDF-1.7\nShared CloudVault PDF"u8.ToArray();
        var nestedFile = await UploadFileAsync(clientA, "guide.pdf", pdfBytes, "application/pdf", folder.Id);
        var rootFileBytes = "root document contents"u8.ToArray();
        var rootFile = await UploadFileAsync(clientA, "readme.txt", rootFileBytes, "text/plain", null);

        // 2. Create password-protected ReadOnly share link
        var shareReq = new CreateShareRequest(
            nestedFile.Id,
            SharePermission.ReadOnly,
            Password: "SharePassword1!",
            ExpiresAtUtc: DateTime.UtcNow.AddDays(1),
            MaxAccessCount: 5);

        var shareRes = await clientA.PostAsJsonAsync("/api/v1/shares", shareReq);
        Assert.Equal(HttpStatusCode.Created, shareRes.StatusCode);
        var createdShare = (await shareRes.Content.ReadFromJsonAsync<CreateShareResponse>())!;
        Assert.StartsWith("cv_", createdShare.ShareToken, StringComparison.Ordinal);

        // Cross-user cannot revoke User A's share
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync($"/api/v1/shares/{createdShare.Share.Id}")).StatusCode);

        // 3. Public share info must not expose internal FileItemId/OwnerId
        var publicInfoRes = await anonClient.GetAsync($"/api/v1/public/shares/{createdShare.ShareToken}");
        Assert.Equal(HttpStatusCode.OK, publicInfoRes.StatusCode);
        var publicInfoJson = await publicInfoRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain(nestedFile.Id.ToString(), publicInfoJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(userA.Id.ToString(), publicInfoJson, StringComparison.OrdinalIgnoreCase);

        // Missing/wrong password -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsJsonAsync(
            $"/api/v1/public/shares/{createdShare.ShareToken}/access",
            new PublicShareAccessRequest(null))).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsJsonAsync(
            $"/api/v1/public/shares/{createdShare.ShareToken}/access",
            new PublicShareAccessRequest("WrongPass"))).StatusCode);

        // ReadOnly link blocks download=true -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await anonClient.PostAsJsonAsync(
            $"/api/v1/public/shares/{createdShare.ShareToken}/access?download=true",
            new PublicShareAccessRequest("SharePassword1!"))).StatusCode);

        // ReadOnly preview with valid password succeeds with nosniff header
        var accessRes = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/shares/{createdShare.ShareToken}/access?download=false",
            new PublicShareAccessRequest("SharePassword1!"));
        Assert.Equal(HttpStatusCode.OK, accessRes.StatusCode);
        Assert.Contains("nosniff", accessRes.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(pdfBytes, await accessRes.Content.ReadAsByteArrayAsync());

        // 4. Dashboard summary & storage usage reflect real totals
        var summaryRes = await clientA.GetAsync("/api/v1/dashboard/summary");
        Assert.Equal(HttpStatusCode.OK, summaryRes.StatusCode);
        var summary = (await summaryRes.Content.ReadFromJsonAsync<DashboardSummaryDto>())!;
        Assert.Equal(2, summary.TotalFiles);
        Assert.Equal(1, summary.TotalFolders);
        Assert.Equal(1, summary.ActiveSharesCount);
        Assert.Equal(pdfBytes.Length + rootFileBytes.Length, summary.UsedBytes);
        Assert.Equal(2, summary.CategoryBreakdown.Count);

        // 5. Revoke share -> public access fails
        Assert.Equal(HttpStatusCode.NoContent, (await clientA.DeleteAsync($"/api/v1/shares/{createdShare.Share.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonClient.GetAsync($"/api/v1/public/shares/{createdShare.ShareToken}")).StatusCode);

        // 6. Soft-delete folder (cascades to nestedFile), verify Trash list & cross-user block
        Assert.Equal(HttpStatusCode.NoContent, (await clientA.DeleteAsync($"/api/v1/folders/{folder.Id}")).StatusCode);
        var trashRes = await clientA.GetAsync("/api/v1/trash");
        Assert.Equal(HttpStatusCode.OK, trashRes.StatusCode);
        var trashItems = (await trashRes.Content.ReadFromJsonAsync<IReadOnlyList<TrashItemDto>>())!;
        Assert.Equal(2, trashItems.Count);

        // Cross-user cannot restore or permanently delete User A's trash
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PostAsync($"/api/v1/trash/{folder.Id}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync($"/api/v1/trash/{folder.Id}")).StatusCode);

        // 7. Restore folder restores both folder and nested file in one batch
        var restoreRes = await clientA.PostAsync($"/api/v1/trash/{folder.Id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreRes.StatusCode);
        var restored = (await restoreRes.Content.ReadFromJsonAsync<RestoreTrashResult>())!;
        Assert.Equal(1, restored.RestoredFolders);
        Assert.Equal(1, restored.RestoredFiles);

        // 8. Soft-delete rootFile & permanently delete it -> releases quota & deletes blob
        Assert.Equal(HttpStatusCode.NoContent, (await clientA.DeleteAsync($"/api/v1/files/{rootFile.Id}")).StatusCode);
        var storageKey = await GetFileStorageKeyAsync(rootFile.Id);

        var permDeleteRes = await clientA.DeleteAsync($"/api/v1/trash/{rootFile.Id}");
        Assert.Equal(HttpStatusCode.OK, permDeleteRes.StatusCode);
        var permDelete = (await permDeleteRes.Content.ReadFromJsonAsync<EmptyTrashResult>())!;
        Assert.Equal(1, permDelete.DeletedFiles);
        Assert.Equal(rootFileBytes.Length, permDelete.ReclaimedBytes);

        using (var scope = _factory.Services.CreateScope())
        {
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            Assert.False(await storage.ExistsAsync(storageKey));

            var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
            var quota = await db.UserStorageQuotas.FirstAsync(q => q.UserId == userA.Id);
            Assert.Equal(pdfBytes.Length, quota.UsedBytes);
        }

        // 9. Verify expired trash background cleanup deletes items older than retention window
        Assert.Equal(HttpStatusCode.NoContent, (await clientA.DeleteAsync($"/api/v1/folders/{folder.Id}")).StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
            var oldDate = DateTime.UtcNow.AddDays(-45);
            await db.Files.IgnoreQueryFilters()
                .Where(f => f.Id == nestedFile.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAtUtc, oldDate));
            await db.Folders.IgnoreQueryFilters()
                .Where(f => f.Id == folder.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAtUtc, oldDate));

            var trashService = scope.ServiceProvider.GetRequiredService<ITrashService>();
            var cleanup = await trashService.CleanupExpiredTrashAsync();
            Assert.True(cleanup.DeletedFiles >= 1);
            Assert.True(cleanup.DeletedFolders >= 1);
        }

        var finalUsageRes = await clientA.GetAsync("/api/v1/dashboard/storage-usage");
        Assert.Equal(HttpStatusCode.OK, finalUsageRes.StatusCode);
        var finalUsage = (await finalUsageRes.Content.ReadFromJsonAsync<StorageUsageDto>())!;
        Assert.Equal(0, finalUsage.UsedBytes);
        Assert.Equal(0, finalUsage.TotalFiles);
        Assert.Equal(0, finalUsage.TrashBytes);
    }

    private async Task<Domain.ValueObjects.StorageKey> GetFileStorageKeyAsync(Guid fileId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
        return await db.Files.IgnoreQueryFilters()
            .Where(f => f.Id == fileId)
            .Select(f => f.StorageKey)
            .FirstAsync();
    }

    private async Task<UserProfileDto> RegisterUserAsync(HttpClient client, string displayName)
    {
        var email = $"p7-{Guid.NewGuid():N}@cloudvault.local";
        var res = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "VaultP@ss123", "VaultP@ss123", displayName));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
        _createdUserIds.Add(auth.User.Id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth.User;
    }

    private static async Task<FileItemDto> UploadFileAsync(
        HttpClient client,
        string fileName,
        byte[] bytes,
        string contentType,
        Guid? folderId)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(content, "file", fileName);

        var url = folderId.HasValue
            ? $"/api/v1/files/upload?folderId={folderId.Value}"
            : "/api/v1/files/upload";

        var res = await client.PostAsync(url, form);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<FileItemDto>())!;
    }
}
