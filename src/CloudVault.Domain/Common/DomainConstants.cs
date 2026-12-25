namespace CloudVault.Domain.Common;

public static class DomainConstants
{
    public const int MaxFileNameLength = 255;
    public const int MaxFolderNameLength = 255;
    public const int MaxExtensionLength = 32;
    public const int MaxContentTypeLength = 255;
    public const int MaxStorageKeyLength = 512;
    public const int MaxStoredNameLength = 128;
    public const int MaxChecksumLength = 128;
    public const int MaxTokenHashLength = 128;
    public const int MaxTokenPrefixLength = 16;
    public const int MaxIpAddressLength = 64;
    public const int MaxUserAgentLength = 512;
    public const int MaxActivityDetailsLength = 1000;
    public const int MaxRevocationReasonLength = 256;

    /// <summary>Default per-user storage quota: 5 GiB.</summary>
    public const long DefaultStorageQuotaBytes = 5L * 1024 * 1024 * 1024;

    /// <summary>Default retention period for trashed items before permanent cleanup.</summary>
    public const int DefaultTrashRetentionDays = 30;
}
