namespace CloudVault.Domain.Enums;

public enum FileActivityType
{
    Uploaded = 1,
    Downloaded = 2,
    Renamed = 3,
    Moved = 4,
    Copied = 5,
    SoftDeleted = 6,
    Restored = 7,
    PermanentlyDeleted = 8,
    Starred = 9,
    Unstarred = 10,
    Shared = 11,
    ShareRevoked = 12,
    FolderCreated = 20,
    FolderRenamed = 21,
    FolderMoved = 22,
    FolderDeleted = 23,
    FolderRestored = 24
}
