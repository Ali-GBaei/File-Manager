using CloudVault.Domain.Common;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.Entities;

public sealed class FileShare : AuditableEntity
{
    public Guid FileItemId { get; private set; }
    public Guid OwnerId { get; private set; }

    /// <summary>SHA-256 hash of the unpredictable public share token (raw token is never persisted).</summary>
    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Short non-sensitive prefix used only to display/identify a link in management UIs.</summary>
    public string TokenPrefix { get; private set; } = string.Empty;

    public SharePermission Permission { get; private set; }
    public string? PasswordHash { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public int? MaxAccessCount { get; private set; }
    public int AccessCount { get; private set; }
    public bool IsRevoked { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    public FileItem FileItem { get; private set; } = null!;

    public bool RequiresPassword => !string.IsNullOrEmpty(PasswordHash);

    private FileShare()
    {
    }

    private FileShare(
        Guid id,
        Guid fileItemId,
        Guid ownerId,
        string tokenHash,
        string tokenPrefix,
        SharePermission permission,
        string? passwordHash,
        DateTime? expiresAtUtc,
        int? maxAccessCount,
        DateTime utcNow)
        : base(id, utcNow)
    {
        FileItemId = fileItemId;
        OwnerId = ownerId;
        TokenHash = tokenHash;
        TokenPrefix = tokenPrefix;
        Permission = permission;
        PasswordHash = passwordHash;
        ExpiresAtUtc = expiresAtUtc;
        MaxAccessCount = maxAccessCount;
    }

    public static FileShare Create(
        Guid fileItemId,
        Guid ownerId,
        string tokenHash,
        string tokenPrefix,
        SharePermission permission,
        string? passwordHash,
        DateTime? expiresAtUtc,
        int? maxAccessCount,
        DateTime utcNow)
    {
        var normalizedUtc = EnsureUtc(utcNow);

        if (fileItemId == Guid.Empty)
        {
            throw new ValidationDomainException("File item ID cannot be empty.", "invalid_file_id");
        }

        if (ownerId == Guid.Empty)
        {
            throw new ValidationDomainException("Owner ID cannot be empty.", "invalid_owner_id");
        }

        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length > DomainConstants.MaxTokenHashLength)
        {
            throw new ValidationDomainException("Share token hash is invalid.", "invalid_share_token");
        }

        if (string.IsNullOrWhiteSpace(tokenPrefix) || tokenPrefix.Length > DomainConstants.MaxTokenPrefixLength)
        {
            throw new ValidationDomainException("Share token prefix is invalid.", "invalid_share_token");
        }

        DateTime? normalizedExpiry = null;
        if (expiresAtUtc.HasValue)
        {
            normalizedExpiry = EnsureUtc(expiresAtUtc.Value);
            if (normalizedExpiry.Value <= normalizedUtc)
            {
                throw new ValidationDomainException("Share expiration time must be in the future.", "invalid_share_expiry");
            }
        }

        if (maxAccessCount.HasValue && maxAccessCount.Value <= 0)
        {
            throw new ValidationDomainException("Maximum access count must be greater than zero.", "invalid_max_access_count");
        }

        return new FileShare(
            Guid.NewGuid(),
            fileItemId,
            ownerId,
            tokenHash.Trim(),
            tokenPrefix.Trim(),
            permission,
            string.IsNullOrWhiteSpace(passwordHash) ? null : passwordHash,
            normalizedExpiry,
            maxAccessCount,
            normalizedUtc);
    }

    public bool IsExpired(DateTime utcNow) =>
        ExpiresAtUtc.HasValue && EnsureUtc(utcNow) >= ExpiresAtUtc.Value;

    public bool HasReachedAccessLimit() =>
        MaxAccessCount.HasValue && AccessCount >= MaxAccessCount.Value;

    public bool IsActiveAt(DateTime utcNow) =>
        !IsRevoked && !IsExpired(utcNow) && !HasReachedAccessLimit();

    public void EnsureAccessible(DateTime utcNow)
    {
        if (IsRevoked)
        {
            throw new InvalidShareStateException("This share link has been revoked.", "share_revoked");
        }

        if (IsExpired(utcNow))
        {
            throw new InvalidShareStateException("This share link has expired.", "share_expired");
        }

        if (HasReachedAccessLimit())
        {
            throw new InvalidShareStateException("This share link has reached its maximum access count.", "share_limit_reached");
        }
    }

    public void RecordAccess(DateTime utcNow)
    {
        EnsureAccessible(utcNow);
        AccessCount++;
        MarkUpdated(utcNow);
    }

    public void Revoke(DateTime utcNow)
    {
        if (IsRevoked)
        {
            return;
        }

        var normalizedUtc = EnsureUtc(utcNow);
        IsRevoked = true;
        RevokedAtUtc = normalizedUtc;
        MarkUpdated(normalizedUtc);
    }

    public bool AllowsDownload() => Permission == SharePermission.ReadAndDownload;
}
