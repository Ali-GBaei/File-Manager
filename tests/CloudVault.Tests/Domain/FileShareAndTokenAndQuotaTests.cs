using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;
using DomainFileShare = CloudVault.Domain.Entities.FileShare;

namespace CloudVault.Tests.Domain;

public sealed class FileShareAndTokenAndQuotaTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FileShare_Should_Enforce_Expiry_AccessLimit_And_Revocation()
    {
        var share = DomainFileShare.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "hashed-token-value",
            "cv_abc12",
            SharePermission.ReadAndDownload,
            passwordHash: null,
            expiresAtUtc: Now.AddHours(1),
            maxAccessCount: 1,
            utcNow: Now);

        Assert.True(share.IsActiveAt(Now));
        Assert.True(share.AllowsDownload());

        share.RecordAccess(Now.AddMinutes(5));
        Assert.Equal(1, share.AccessCount);
        Assert.False(share.IsActiveAt(Now.AddMinutes(6)));
        Assert.Throws<InvalidShareStateException>(() => share.RecordAccess(Now.AddMinutes(6)));

        share.Revoke(Now.AddMinutes(10));
        Assert.True(share.IsRevoked);
        Assert.Throws<InvalidShareStateException>(() => share.EnsureAccessible(Now.AddMinutes(11)));
    }

    [Fact]
    public void FileShare_Should_Reject_Past_Expiration()
    {
        Assert.Throws<ValidationDomainException>(() =>
            DomainFileShare.Create(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "hash",
                "cv_1",
                SharePermission.ReadOnly,
                null,
                Now.AddMinutes(-5),
                null,
                Now));
    }

    [Fact]
    public void RefreshToken_Should_Track_Active_Expired_And_Revoked_State()
    {
        var token = RefreshToken.Create(
            Guid.NewGuid(),
            "token-hash",
            Now,
            Now.AddDays(7),
            jwtId: "jti-1",
            createdByIp: "127.0.0.1");

        Assert.True(token.IsActive(Now.AddDays(1)));
        Assert.False(token.IsActive(Now.AddDays(7)));

        token.Revoke(Now.AddHours(1), "Rotated", "127.0.0.1", "new-token-hash");
        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(Now.AddHours(2)));
        Assert.Equal("new-token-hash", token.ReplacedByTokenHash);
    }

    [Fact]
    public void UserStorageQuota_Should_Reserve_Release_And_Throw_When_Exceeded()
    {
        var quota = UserStorageQuota.Create(Guid.NewGuid(), 1000, Now);

        quota.Reserve(600, Now.AddMinutes(1));
        Assert.Equal(600, quota.UsedBytes);
        Assert.Equal(400, quota.AvailableBytes);
        Assert.Equal(60d, quota.UsagePercentage);

        Assert.Throws<StorageQuotaExceededException>(() => quota.Reserve(401, Now.AddMinutes(2)));
        Assert.Equal(600, quota.UsedBytes);

        quota.Release(800, Now.AddMinutes(3));
        Assert.Equal(0, quota.UsedBytes);
        Assert.Equal(1000, quota.AvailableBytes);
    }
}
