using CloudVault.Application.Common.Models;
using CloudVault.Application.Files.DTOs;

namespace CloudVault.Application.Files.Interfaces;

public interface IFileService
{
    Task<FileItemDto> UploadAsync(
        Guid ownerId,
        Guid? folderId,
        UploadFileInput input,
        CancellationToken cancellationToken = default);

    Task<BatchUploadResult> UploadManyAsync(
        Guid ownerId,
        Guid? folderId,
        IReadOnlyList<UploadFileInput> inputs,
        CancellationToken cancellationToken = default);

    Task<PagedResult<FileItemDto>> ListAsync(
        Guid ownerId,
        FileListQuery query,
        CancellationToken cancellationToken = default);

    Task<FileItemDto> GetByIdAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileDownloadResult> DownloadAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileItemDto> RenameAsync(
        Guid ownerId,
        Guid fileId,
        RenameFileRequest request,
        CancellationToken cancellationToken = default);

    Task<FileItemDto> MoveAsync(
        Guid ownerId,
        Guid fileId,
        MoveFileRequest request,
        CancellationToken cancellationToken = default);

    Task<FileItemDto> CopyAsync(
        Guid ownerId,
        Guid fileId,
        CopyFileRequest request,
        CancellationToken cancellationToken = default);

    Task<FileItemDto> SetStarredAsync(
        Guid ownerId,
        Guid fileId,
        SetStarredRequest request,
        CancellationToken cancellationToken = default);

    Task SoftDeleteAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default);
}
