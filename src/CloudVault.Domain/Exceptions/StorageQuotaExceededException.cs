namespace CloudVault.Domain.Exceptions;

public sealed class StorageQuotaExceededException : DomainException
{
    public long QuotaBytes { get; }
    public long UsedBytes { get; }
    public long RequestedBytes { get; }

    public StorageQuotaExceededException(long quotaBytes, long usedBytes, long requestedBytes)
        : base(
            "storage_quota_exceeded",
            $"Storage quota exceeded. Requested {requestedBytes} bytes, but only {Math.Max(0, quotaBytes - usedBytes)} bytes are available.")
    {
        QuotaBytes = quotaBytes;
        UsedBytes = usedBytes;
        RequestedBytes = requestedBytes;
    }
}
