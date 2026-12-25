using CloudVault.Domain.Common;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.ValueObjects;

/// <summary>
/// Represents a safe, relative, provider-agnostic storage key (e.g. "{ownerId}/2026/12/{storedName}").
/// Rejects rooted paths, drive prefixes, UNC paths, and traversal segments.
/// </summary>
public sealed record StorageKey
{
    public string Value { get; }

    private StorageKey(string value)
    {
        Value = value;
    }

    public static StorageKey FromRelativePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationDomainException("Storage key cannot be empty.", "invalid_storage_key");
        }

        if (value.Contains('\0', StringComparison.Ordinal))
        {
            throw new ValidationDomainException("Storage key cannot contain null characters.", "invalid_storage_key");
        }

        var raw = value.Trim();

        // Reject Windows drive letters (e.g., "C:\foo" or "D:/foo"), UNC paths, and leading separators.
        if (raw.StartsWith('/') || raw.StartsWith('\\') ||
            (raw.Length >= 2 && char.IsAsciiLetter(raw[0]) && raw[1] == ':'))
        {
            throw new ValidationDomainException("Storage key must be a relative path.", "invalid_storage_key");
        }

        var normalized = raw.Replace('\\', '/');

        if (normalized.Length > DomainConstants.MaxStorageKeyLength)
        {
            throw new ValidationDomainException(
                $"Storage key cannot exceed {DomainConstants.MaxStorageKeyLength} characters.",
                "invalid_storage_key");
        }

        if (normalized.EndsWith('/'))
        {
            throw new ValidationDomainException("Storage key cannot end with a path separator.", "invalid_storage_key");
        }

        var segments = normalized.Split('/', StringSplitOptions.None);
        foreach (var segment in segments)
        {
            if (string.IsNullOrWhiteSpace(segment) ||
                segment == "." ||
                segment == ".." ||
                segment.Any(char.IsControl))
            {
                throw new ValidationDomainException(
                    "Storage key contains an invalid or traversal path segment.",
                    "invalid_storage_key");
            }
        }

        return new StorageKey(normalized);
    }

    public static StorageKey CreateForUser(Guid ownerId, DateTime utcNow, string storedName)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ValidationDomainException("Owner ID cannot be empty.", "invalid_owner_id");
        }

        if (string.IsNullOrWhiteSpace(storedName) ||
            storedName.Contains('/') ||
            storedName.Contains('\\') ||
            storedName is "." or "..")
        {
            throw new ValidationDomainException("Stored file name must be a single safe filename.", "invalid_stored_name");
        }

        var utc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
        var key = $"{ownerId:N}/{utc:yyyy}/{utc:MM}/{storedName.Trim()}";
        return FromRelativePath(key);
    }

    public override string ToString() => Value;
}
