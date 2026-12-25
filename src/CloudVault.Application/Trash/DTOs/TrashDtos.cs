using CloudVault.Domain.Enums;

namespace CloudVault.Application.Trash.DTOs;

public sealed record TrashItemDto(
    Guid Id,
    TargetEntityType ItemType,
    string Name,
    long? SizeBytes,
    FileCategory? Category,
    string? ContentType,
    DateTime DeletedAtUtc,
    DateTime ExpiresAtUtc,
    Guid? DeletedBatchId);

public sealed record RestoreTrashResult(
    int RestoredFolders,
    int RestoredFiles);

public sealed record EmptyTrashResult(
    int DeletedFolders,
    int DeletedFiles,
    long ReclaimedBytes);
