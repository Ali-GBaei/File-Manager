using CloudVault.Domain.Common;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.Entities;

public sealed class UserStorageQuota : AuditableEntity
{
    public Guid UserId { get; private set; }
    public long QuotaBytes { get; private set; }
    public long UsedBytes { get; private set; }

    public long AvailableBytes => Math.Max(0, QuotaBytes - UsedBytes);

    public double UsagePercentage =>
        QuotaBytes <= 0 ? 100d : Math.Min(100d, Math.Round((double)UsedBytes / QuotaBytes * 100d, 2));

    private UserStorageQuota()
    {
    }

    private UserStorageQuota(Guid id, Guid userId, long quotaBytes, DateTime utcNow)
        : base(id, utcNow)
    {
        UserId = userId;
        QuotaBytes = quotaBytes;
        UsedBytes = 0;
    }

    public static UserStorageQuota Create(Guid userId, long quotaBytes, DateTime utcNow)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationDomainException("User ID cannot be empty.", "invalid_user_id");
        }

        if (quotaBytes <= 0)
        {
            throw new ValidationDomainException("Storage quota must be greater than zero.", "invalid_quota");
        }

        return new UserStorageQuota(Guid.NewGuid(), userId, quotaBytes, utcNow);
    }

    public static UserStorageQuota CreateDefault(Guid userId, DateTime utcNow) =>
        Create(userId, DomainConstants.DefaultStorageQuotaBytes, utcNow);

    public bool CanReserve(long additionalBytes)
    {
        if (additionalBytes < 0)
        {
            throw new ValidationDomainException("Additional bytes cannot be negative.", "invalid_file_size");
        }

        return UsedBytes <= QuotaBytes - additionalBytes;
    }

    public void EnsureCanReserve(long additionalBytes)
    {
        if (!CanReserve(additionalBytes))
        {
            throw new StorageQuotaExceededException(QuotaBytes, UsedBytes, additionalBytes);
        }
    }

    public void Reserve(long bytes, DateTime utcNow)
    {
        EnsureCanReserve(bytes);
        UsedBytes += bytes;
        MarkUpdated(utcNow);
    }

    public void Release(long bytes, DateTime utcNow)
    {
        if (bytes < 0)
        {
            throw new ValidationDomainException("Released bytes cannot be negative.", "invalid_file_size");
        }

        UsedBytes = Math.Max(0, UsedBytes - bytes);
        MarkUpdated(utcNow);
    }

    public void UpdateQuota(long newQuotaBytes, DateTime utcNow)
    {
        if (newQuotaBytes <= 0)
        {
            throw new ValidationDomainException("Storage quota must be greater than zero.", "invalid_quota");
        }

        QuotaBytes = newQuotaBytes;
        MarkUpdated(utcNow);
    }
}
