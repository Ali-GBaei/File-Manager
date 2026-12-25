using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CloudVault.Application.Auth;
using CloudVault.Application.Auth.DTOs;
using CloudVault.Infrastructure.Identity;
using CloudVault.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CloudVault.IntegrationTests.Api;

[Collection(CloudVaultApiCollection.Name)]
public sealed class AuthEndpointsTests : IAsyncLifetime
{
    private readonly CloudVaultApiFactory _factory;
    private readonly List<Guid> _createdUserIds = [];

    public AuthEndpointsTests(CloudVaultApiFactory factory)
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

        foreach (var userId in _createdUserIds)
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is not null)
            {
                await userManager.DeleteAsync(user);
            }
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Register_Login_Profile_Refresh_ReuseDetection_And_Logout_Flow_Should_Work()
    {
        using var client = _factory.CreateClient();
        var email = $"test-{Guid.NewGuid():N}@cloudvault.local";

        // 1. Register
        var registerReq = new RegisterRequest(email, "VaultP@ss123", "VaultP@ss123", "Test User");
        var registerRes = await client.PostAsJsonAsync("/api/v1/auth/register", registerReq);
        Assert.Equal(HttpStatusCode.Created, registerRes.StatusCode);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        _createdUserIds.Add(auth.User.Id);
        Assert.Contains(Roles.User, auth.User.Roles);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));

        // Verify default storage quota was created in SQL Server
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CloudVaultDbContext>();
            var quota = await db.UserStorageQuotas.FirstOrDefaultAsync(q => q.UserId == auth.User.Id);
            Assert.NotNull(quota);
            Assert.True(quota.QuotaBytes > 0);
        }

        // 2. Duplicate register -> 409 Conflict
        var duplicateRes = await client.PostAsJsonAsync("/api/v1/auth/register", registerReq);
        Assert.Equal(HttpStatusCode.Conflict, duplicateRes.StatusCode);

        // 3. Unauthenticated /me -> 401
        var unauthMe = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMe.StatusCode);

        // 4. Authenticated /me & profile update
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meRes = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);

        var updateRes = await client.PutAsJsonAsync("/api/v1/auth/me", new UpdateProfileRequest("Updated Name"));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updatedProfile = await updateRes.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.Equal("Updated Name", updatedProfile?.DisplayName);

        // 5. Refresh token rotation
        var firstRefreshToken = auth.RefreshToken;
        var refreshRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(firstRefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);

        var rotated = await refreshRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(rotated);
        Assert.NotEqual(firstRefreshToken, rotated.RefreshToken);

        // 6. Reuse detection: presenting old revoked token must return 401 and revoke replacement token too
        var reuseRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(firstRefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseRes.StatusCode);

        var afterReuseRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuseRes.StatusCode);

        // 7. Wrong password login -> 401
        var badLoginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "WrongP@ss1!"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLoginRes.StatusCode);

        // 8. Valid login + Change password -> revokes refresh token
        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "VaultP@ss123"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var loggedIn = await loginRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(loggedIn);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loggedIn.AccessToken);
        var changePwdRes = await client.PostAsJsonAsync(
            "/api/v1/auth/change-password",
            new ChangePasswordRequest("VaultP@ss123", "NewVaultP@ss456", "NewVaultP@ss456"));
        Assert.Equal(HttpStatusCode.NoContent, changePwdRes.StatusCode);

        var oldRefreshAfterPwdChange = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(loggedIn.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefreshAfterPwdChange.StatusCode);

        // 9. Login with new password + Logout
        var newLoginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "NewVaultP@ss456"));
        Assert.Equal(HttpStatusCode.OK, newLoginRes.StatusCode);
        var newSession = await newLoginRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(newSession);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newSession.AccessToken);
        var logoutRes = await client.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest(newSession.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logoutRes.StatusCode);

        var refreshAfterLogout = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(newSession.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterLogout.StatusCode);
    }

    [Fact]
    public async Task Register_With_Invalid_Payload_Should_Return_BadRequest_ValidationProblemDetails()
    {
        using var client = _factory.CreateClient();
        var badReq = new RegisterRequest("not-an-email", "weak", "mismatch", "A");

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", badReq);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("validation_failed", body, StringComparison.Ordinal);
    }
}
