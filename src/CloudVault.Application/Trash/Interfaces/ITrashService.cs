using CloudVault.Application.Trash.DTOs;

namespace CloudVault.Application.Trash.Interfaces;

public interface ITrashService
{
    Task<IReadOnlyList<TrashItemDto>> ListAsync(Guid ownerId, CancellationToken cancellationToken = default);
    Task<RestoreTrashResult> RestoreAsync(Guid ownerId, Guid itemId, CancellationToken cancellationToken = default);
    Task<EmptyTrashResult> PermanentlyDeleteAsync(Guid ownerId, Guid itemId, CancellationToken cancellationToken = default);
    Task<EmptyTrashResult> EmptyTrashAsync(Guid ownerId, CancellationToken cancellationToken = default);
    Task<EmptyTrashResult> CleanupExpiredTrashAsync(CancellationToken cancellationToken = default);
}
