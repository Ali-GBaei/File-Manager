using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Shares.DTOs;

namespace CloudVault.Application.Shares.Interfaces;

public interface IShareService
{
    Task<CreateShareResponse> CreateAsync(
        Guid ownerId,
        CreateShareRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShareDto>> ListAsync(
        Guid ownerId,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        Guid ownerId,
        Guid shareId,
        CancellationToken cancellationToken = default);

    Task<PublicShareInfoDto> GetPublicInfoAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task<FileDownloadResult> AccessPublicFileAsync(
        string token,
        PublicShareAccessRequest? request,
        bool isDownload,
        CancellationToken cancellationToken = default);
}
