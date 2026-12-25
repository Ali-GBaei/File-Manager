using CloudVault.Domain.Enums;

namespace CloudVault.Application.Files.DTOs;

public sealed record FileItemDto(
    Guid Id,
    string OriginalName,
    string Extension,
    string ContentType,
    FileCategory Category,
    long SizeBytes,
    string Checksum,
    Guid? FolderId,
    bool IsStarred,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record FileListQuery(
    Guid? FolderId = null,
    string? Search = null,
    FileCategory? Category = null,
    bool? StarredOnly = null,
    bool? RecentOnly = null,
    string SortBy = "createdAt",
    bool SortDescending = true,
    int Page = 1,
    int PageSize = 25);

public sealed record RenameFileRequest(string Name);

public sealed record MoveFileRequest(Guid? TargetFolderId);

public sealed record CopyFileRequest(Guid? TargetFolderId, string? NewName = null);

public sealed record SetStarredRequest(bool IsStarred);

public sealed record UploadFileInput(
    string OriginalFileName,
    long? DeclaredSizeBytes,
    Stream Content);

public sealed record FileUploadError(
    string FileName,
    string Code,
    string Message);

public sealed record BatchUploadResult(
    IReadOnlyList<FileItemDto> Uploaded,
    IReadOnlyList<FileUploadError> Failed);

public sealed record FileDownloadResult(
    Stream Content,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Checksum);
