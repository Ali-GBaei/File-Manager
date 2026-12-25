using CloudVault.Application.Files.DTOs;

namespace CloudVault.Application.Folders.DTOs;

public sealed record FolderDto(
    Guid Id,
    string Name,
    Guid? ParentFolderId,
    bool IsStarred,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    int SubFolderCount,
    int FileCount);

public sealed record BreadcrumbItemDto(Guid Id, string Name);

public sealed record FolderDetailsDto(
    Guid Id,
    string Name,
    Guid? ParentFolderId,
    bool IsStarred,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<BreadcrumbItemDto> Breadcrumbs,
    IReadOnlyList<FolderDto> SubFolders,
    IReadOnlyList<FileItemDto> Files);

public sealed record CreateFolderRequest(string Name, Guid? ParentFolderId = null);

public sealed record UpdateFolderRequest(string Name);

public sealed record MoveFolderRequest(Guid? TargetParentFolderId);
