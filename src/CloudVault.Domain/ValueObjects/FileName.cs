using System.Buffers;
using CloudVault.Domain.Common;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.ValueObjects;

/// <summary>
/// Represents a validated display name for a file or folder.
/// Prevents path separators, control characters, traversal names, and reserved Windows device names.
/// </summary>
public sealed record FileName
{
    private static readonly SearchValues<char> ForbiddenChars = SearchValues.Create(['/', '\\', '<', '>', ':', '"', '|', '?', '*']);

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public string Value { get; }
    public string NormalizedValue { get; }

    private FileName(string value)
    {
        Value = value;
        NormalizedValue = value.ToUpperInvariant();
    }

    public static FileName Create(string value, int maxLength = DomainConstants.MaxFileNameLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationDomainException("Name cannot be empty.", "invalid_name");
        }

        var trimmed = value.Trim();

        if (trimmed.Length > maxLength)
        {
            throw new ValidationDomainException($"Name cannot exceed {maxLength} characters.", "invalid_name");
        }

        if (trimmed is "." or "..")
        {
            throw new ValidationDomainException("Name cannot be '.' or '..'.", "invalid_name");
        }

        if (trimmed.EndsWith('.'))
        {
            throw new ValidationDomainException("Name cannot end with a period.", "invalid_name");
        }

        if (trimmed.AsSpan().ContainsAny(ForbiddenChars) || trimmed.Any(char.IsControl))
        {
            throw new ValidationDomainException("Name contains invalid characters.", "invalid_name");
        }

        var baseName = GetBaseNameWithoutExtension(trimmed);
        if (ReservedDeviceNames.Contains(baseName))
        {
            throw new ValidationDomainException($"'{trimmed}' is a reserved system name.", "invalid_name");
        }

        return new FileName(trimmed);
    }

    public string GetExtension()
    {
        var lastDot = Value.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == Value.Length - 1)
        {
            return string.Empty;
        }

        return Value[lastDot..].ToLowerInvariant();
    }

    private static string GetBaseNameWithoutExtension(string name)
    {
        var firstDot = name.IndexOf('.', StringComparison.Ordinal);
        return firstDot >= 0 ? name[..firstDot] : name;
    }

    public override string ToString() => Value;
}
