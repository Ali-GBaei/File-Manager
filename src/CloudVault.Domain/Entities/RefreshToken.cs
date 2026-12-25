using CloudVault.Domain.Common;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.Entities;

public sealed class RefreshToken : Entity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public string? JwtId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? CreatedByIp { get; private set; }
    public string? RevokedByIp { get; private set; }
    public string? RevocationReason { get; private set; }
    public string? UserAgent { get; private set; }

    public bool IsRevoked => RevokedAtUtc.HasValue;

    private RefreshToken()
    {
    }

    private RefreshToken(
        Guid id,
        Guid userId,
        string tokenHash,
        string? jwtId,
        DateTime createdAtUtc,
        DateTime expiresAtUtc,
        string? createdByIp,
        string? userAgent)
        : base(id)
    {
        UserId = userId;
        TokenHash = tokenHash;
        JwtId = jwtId;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        CreatedByIp = createdByIp;
        UserAgent = userAgent;
    }

    public static RefreshToken Create(
        Guid userId,
        string tokenHash,
        DateTime createdAtUtc,
        DateTime expiresAtUtc,
        string? jwtId = null,
        string? createdByIp = null,
        string? userAgent = null)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationDomainException("User ID cannot be empty.", "invalid_user_id");
        }

        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length > DomainConstants.MaxTokenHashLength)
        {
            throw new ValidationDomainException("Refresh token hash is invalid.", "invalid_refresh_token");
        }

        var created = NormalizeUtc(createdAtUtc);
        var expires = NormalizeUtc(expiresAtUtc);
        if (expires <= created)
        {
            throw new ValidationDomainException("Refresh token expiration must be after creation time.", "invalid_refresh_token_expiry");
        }

        return new RefreshToken(
            Guid.NewGuid(),
            userId,
            tokenHash.Trim(),
            TruncateOrNull(jwtId, DomainConstants.MaxTokenHashLength),
            created,
            expires,
            TruncateOrNull(createdByIp, DomainConstants.MaxIpAddressLength),
            TruncateOrNull(userAgent, DomainConstants.MaxUserAgentLength));
    }

    public bool IsExpired(DateTime utcNow) => NormalizeUtc(utcNow) >= ExpiresAtUtc;

    public bool IsActive(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(
        DateTime utcNow,
        string? reason = null,
        string? revokedByIp = null,
        string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = NormalizeUtc(utcNow);
        RevocationReason = TruncateOrNull(reason, DomainConstants.MaxRevocationReasonLength);
        RevokedByIp = TruncateOrNull(revokedByIp, DomainConstants.MaxIpAddressLength);
        ReplacedByTokenHash = TruncateOrNull(replacedByTokenHash, DomainConstants.MaxTokenHashLength);
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private static string? TruncateOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
