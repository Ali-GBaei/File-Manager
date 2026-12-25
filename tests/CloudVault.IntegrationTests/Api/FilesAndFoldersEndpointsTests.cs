using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CloudVault.Application.Auth.DTOs;
using CloudVault.Application.Common.Models;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Folders.DTOs;
using CloudVault.Domain.Enums;
using CloudVault.Infrastructure.Identity;
using CloudVault.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CloudVault.IntegrationTests.Api;

[Collection(CloudVaultApiCollection.Name)]
public sealed class FilesAndFoldersEndpointsTests : IAsyncLifetime
{
    private readonly CloudVaultApiFactory _factory;
    private readonly List<Guid> _createdUserIds = [];

    public FilesAndFoldersEndpointsTests(CloudVaultApiFactory factory)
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

        // Delete restricted child records before deleting users.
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
    public async Task Folders_And_Files_Full_Lifecycle_With_CrossUser_Isolation_Should_Work()
    {
        using var clientA = _factory.CreateClient();
        using var clientB = _factory.CreateClient();

        var userA = await RegisterUserAsync(clientA, "User A");
        var userB = await RegisterUserAsync(clientB, "User B");

        // --- Folder Hierarchy & Circular Move Prevention ---
        var rootRes = await clientA.PostAsJsonAsync("/api/v1/folders", new CreateFolderRequest("Projects"));
        Assert.Equal(HttpStatusCode.Created, rootRes.StatusCode);
        var rootFolder = (await rootRes.Content.ReadFromJsonAsync<FolderDto>())!;

        // Duplicate name -> 409 Conflict
        var dupFolderRes = await clientA.PostAsJsonAsync("/api/v1/folders", new CreateFolderRequest("projects"));
        Assert.Equal(HttpStatusCode.Conflict, dupFolderRes.StatusCode);

        var childRes = await clientA.PostAsJsonAsync("/api/v1/folders", new CreateFolderRequest("2026", rootFolder.Id));
        Assert.Equal(HttpStatusCode.Created, childRes.StatusCode);
        var childFolder = (await childRes.Content.ReadFromJsonAsync<FolderDto>())!;

        // Circular move: moving rootFolder into its child must fail with 400
        var circularMoveRes = await clientA.PostAsJsonAsync(
            $"/api/v1/folders/{rootFolder.Id}/move",
            new MoveFolderRequest(childFolder.Id));
        Assert.Equal(HttpStatusCode.BadRequest, circularMoveRes.StatusCode);
        var circularBody = await circularMoveRes.Content.ReadAsStringAsync();
        Assert.Contains("circular_folder_hierarchy", circularBody, StringComparison.Ordinal);

        // --- Single File Upload (Valid PDF) ---
        var pdfBytes = "%PDF-1.7\nCloudVault Integration Test Document"u8.ToArray();
        using var uploadForm = CreateFileForm("report.pdf", pdfBytes, "application/octet-stream");
        var uploadRes = await clientA.PostAsync($"/api/v1/files/upload?folderId={childFolder.Id}", uploadForm);
        Assert.Equal(HttpStatusCode.Created, uploadRes.StatusCode);
        var uploadedFile = (await uploadRes.Content.ReadFromJsonAsync<FileItemDto>())!;

        // Server must ignore spoofed client Content-Type and derive application/pdf
        Assert.Equal("application/pdf", uploadedFile.ContentType);
        Assert.Equal(FileCategory.Pdf, uploadedFile.Category);
        Assert.Equal(pdfBytes.Length, uploadedFile.SizeBytes);

        // --- Batch Upload (1 valid TXT + 1 disguised EXE as PNG) ---
        using var batchForm = new MultipartFormDataContent();
        var txtBytes = "hello cloudvault"u8.ToArray();
        var txtContent = new ByteArrayContent(txtBytes);
        txtContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        batchForm.Add(txtContent, "files", "notes.txt");

        byte[] fakeExePng = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00];
        var fakeContent = new ByteArrayContent(fakeExePng);
        fakeContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        batchForm.Add(fakeContent, "files", "evil.png");

        var batchRes = await clientA.PostAsync("/api/v1/files/upload/batch", batchForm);
        Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);
        var batchResult = (await batchRes.Content.ReadFromJsonAsync<BatchUploadResult>())!;
        Assert.Single(batchResult.Uploaded);
        Assert.Single(batchResult.Failed);
        Assert.Equal("evil.png", batchResult.Failed[0].FileName);

        // --- Folder Details & Breadcrumbs ---
        var detailsRes = await clientA.GetAsync($"/api/v1/folders/{childFolder.Id}");
        Assert.Equal(HttpStatusCode.OK, detailsRes.StatusCode);
        var details = (await detailsRes.Content.ReadFromJsonAsync<FolderDetailsDto>())!;
        Assert.Equal(2, details.Breadcrumbs.Count);
        Assert.Equal("Projects", details.Breadcrumbs[0].Name);
        Assert.Equal("2026", details.Breadcrumbs[1].Name);
        Assert.Single(details.Files);

        // --- Download with Security Headers ---
        var downloadRes = await clientA.GetAsync($"/api/v1/files/{uploadedFile.Id}/download");
        Assert.Equal(HttpStatusCode.OK, downloadRes.StatusCode);
        Assert.Contains("nosniff", downloadRes.Headers.GetValues("X-Content-Type-Options"));
        var downloadedBytes = await downloadRes.Content.ReadAsByteArrayAsync();
        Assert.Equal(pdfBytes, downloadedBytes);

        // --- Rename (valid + disallow turning into .exe) ---
        var renameRes = await clientA.PutAsJsonAsync(
            $"/api/v1/files/{uploadedFile.Id}/rename",
            new RenameFileRequest("annual-report.pdf"));
        Assert.Equal(HttpStatusCode.OK, renameRes.StatusCode);
        var renamed = (await renameRes.Content.ReadFromJsonAsync<FileItemDto>())!;
        Assert.Equal("annual-report.pdf", renamed.OriginalName);

        var badRenameRes = await clientA.PutAsJsonAsync(
            $"/api/v1/files/{uploadedFile.Id}/rename",
            new RenameFileRequest("annual-report.exe"));
        Assert.Equal(HttpStatusCode.BadRequest, badRenameRes.StatusCode);

        // --- Copy & List Search/Filter ---
        var copyRes = await clientA.PostAsJsonAsync(
            $"/api/v1/files/{uploadedFile.Id}/copy",
            new CopyFileRequest(rootFolder.Id, "copy-report.pdf"));
        Assert.Equal(HttpStatusCode.Created, copyRes.StatusCode);
        var copiedFile = (await copyRes.Content.ReadFromJsonAsync<FileItemDto>())!;
        Assert.NotEqual(uploadedFile.Id, copiedFile.Id);

        var listRes = await clientA.GetAsync("/api/v1/files?search=report&category=Pdf&page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        var list = (await listRes.Content.ReadFromJsonAsync<PagedResult<FileItemDto>>())!;
        Assert.Equal(2, list.TotalCount);

        // --- Verify UserStorageQuota UsedBytes updated accurately ---
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
            var quota = await db.UserStorageQuotas.FirstAsync(q => q.UserId == userA.Id);
            Assert.Equal(pdfBytes.Length * 2 + txtBytes.Length, quota.UsedBytes);
        }

        // --- Cross-User Authorization / IDOR Checks (User B MUST NOT access User A's resources) ---
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/files/{uploadedFile.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/files/{uploadedFile.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PutAsJsonAsync($"/api/v1/files/{uploadedFile.Id}/rename", new RenameFileRequest("hacked.pdf"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PostAsJsonAsync($"/api/v1/files/{uploadedFile.Id}/move", new MoveFileRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PostAsJsonAsync($"/api/v1/files/{uploadedFile.Id}/copy", new CopyFileRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync($"/api/v1/files/{uploadedFile.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/folders/{rootFolder.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync($"/api/v1/folders/{rootFolder.Id}")).StatusCode);

        // User B also cannot upload into User A's folder
        using var sneakyUpload = CreateFileForm("sneaky.txt", "nope"u8.ToArray(), "text/plain");
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PostAsync($"/api/v1/files/upload?folderId={rootFolder.Id}", sneakyUpload)).StatusCode);

        // --- Cascading Soft-Delete of Folder shares one DeletedBatchId ---
        var deleteFolderRes = await clientA.DeleteAsync($"/api/v1/folders/{rootFolder.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteFolderRes.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
            var deletedFolders = await db.Folders.IgnoreQueryFilters()
                .Where(f => f.OwnerId == userA.Id)
                .ToListAsync();
            var deletedFiles = await db.Files.IgnoreQueryFilters()
                .Where(f => f.OwnerId == userA.Id && (f.Id == uploadedFile.Id || f.Id == copiedFile.Id))
                .ToListAsync();

            Assert.All(deletedFolders, f => Assert.True(f.IsDeleted));
            Assert.All(deletedFiles, f => Assert.True(f.IsDeleted));

            var batchId = deletedFolders[0].DeletedBatchId;
            Assert.NotNull(batchId);
            Assert.All(deletedFolders, f => Assert.Equal(batchId, f.DeletedBatchId));
            Assert.All(deletedFiles, f => Assert.Equal(batchId, f.DeletedBatchId));
        }

        // Prevent unused warning
        Assert.NotEqual(userA.Id, userB.Id);
    }

    private async Task<UserProfileDto> RegisterUserAsync(HttpClient client, string displayName)
    {
        var email = $"ff-{Guid.NewGuid():N}@cloudvault.local";
        var res = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "VaultP@ss123", "VaultP@ss123", displayName));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
        _createdUserIds.Add(auth.User.Id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth.User;
    }

    private static MultipartFormDataContent CreateFileForm(string fileName, byte[] bytes, string contentType)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(content, "file", fileName);
        return form;
    }
}
