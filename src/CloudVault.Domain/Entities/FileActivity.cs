using CloudVault.Domain.Common;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Domain.Entities;

public sealed class FileActivity : Entity
{
    public Guid UserId { get; private set; }
    public FileActivityType ActivityType { get; private set; }
    public TargetEntityType TargetType { get; private set; }
    public Guid TargetId { get; private set; }
    public string TargetName { get; private set; } = string.Empty;
    public string? Details { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    private FileActivity()
    {
    }

    private FileActivity(
        Guid id,
        Guid userId,
        FileActivityType activityType,
        TargetEntityType targetType,
        Guid targetId,
        string targetName,
        string? details,
        string? ipAddress,
        DateTime occurredAtUtc)
        : base(id)
    {
        UserId = userId;
        ActivityType = activityType;
        TargetType = targetType;
        TargetId = targetId;
        TargetName = targetName;
        Details = details;
        IpAddress = ipAddress;
        OccurredAtUtc = occurredAtUtc;
    }

    public static FileActivity Create(
        Guid userId,
        FileActivityType activityType,
        TargetEntityType targetType,
        Guid targetId,
        string targetName,
        DateTime occurredAtUtc,
        string? details = null,
        string? ipAddress = null)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationDomainException("User ID cannot be empty.", "invalid_user_id");
        }

        if (targetId == Guid.Empty)
        {
            throw new ValidationDomainException("Target ID cannot be empty.", "invalid_target_id");
        }

        if (string.IsNullOrWhiteSpace(targetName))
        {
            throw new ValidationDomainException("Target name cannot be empty.", "invalid_name");
        }

        var utc = occurredAtUtc.Kind switch
        {
            DateTimeKind.Utc => occurredAtUtc,
            DateTimeKind.Local => occurredAtUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc)
        };

        var safeName = targetName.Trim();
        if (safeName.Length > DomainConstants.MaxFileNameLength)
        {
            safeName = safeName[..DomainConstants.MaxFileNameLength];
        }

        var safeDetails = string.IsNullOrWhiteSpace(details)
            ? null
            : details.Trim().Length > DomainConstants.MaxActivityDetailsLength
                ? details.Trim()[..DomainConstants.MaxActivityDetailsLength]
                : details.Trim();

        var safeIp = string.IsNullOrWhiteSpace(ipAddress)
            ? null
            : ipAddress.Trim().Length > DomainConstants.MaxIpAddressLength
                ? ipAddress.Trim()[..DomainConstants.MaxIpAddressLength]
                : ipAddress.Trim();

        return new FileActivity(
            Guid.NewGuid(),
            userId,
            activityType,
            targetType,
            targetId,
            safeName,
            safeDetails,
            safeIp,
            utc);
    }
}
