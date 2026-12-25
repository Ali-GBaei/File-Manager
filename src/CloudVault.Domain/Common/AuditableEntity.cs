namespace CloudVault.Domain.Common;

public abstract class AuditableEntity : Entity
{
    public DateTime CreatedAtUtc { get; protected set; }
    public DateTime UpdatedAtUtc { get; protected set; }

    protected AuditableEntity()
    {
    }

    protected AuditableEntity(Guid id, DateTime utcNow)
        : base(id)
    {
        var normalized = EnsureUtc(utcNow);
        CreatedAtUtc = normalized;
        UpdatedAtUtc = normalized;
    }

    protected void MarkUpdated(DateTime utcNow)
    {
        UpdatedAtUtc = EnsureUtc(utcNow);
    }

    protected static DateTime EnsureUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
}
