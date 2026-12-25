using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Folders.DTOs;

namespace CloudVault.Application.Folders.Interfaces;

public interface IFolderService
{
    Task<FolderDto> CreateAsync(
        Guid ownerId,
        CreateFolderRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FolderDto>> ListAsync(
        Guid ownerId,
        Guid? parentFolderId,
        bool? starredOnly = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<FolderDetailsDto> GetByIdAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken = default);

    Task<FolderDto> RenameAsync(
        Guid ownerId,
        Guid folderId,
        UpdateFolderRequest request,
        CancellationToken cancellationToken = default);

    Task<FolderDto> MoveAsync(
        Guid ownerId,
        Guid folderId,
        MoveFolderRequest request,
        CancellationToken cancellationToken = default);

    Task<FolderDto> SetStarredAsync(
        Guid ownerId,
        Guid folderId,
        SetStarredRequest request,
        CancellationToken cancellationToken = default);

    Task SoftDeleteAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken = default);
}
