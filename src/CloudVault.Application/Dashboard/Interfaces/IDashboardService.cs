using CloudVault.Application.Dashboard.DTOs;

namespace CloudVault.Application.Dashboard.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid ownerId, CancellationToken cancellationToken = default);
    Task<StorageUsageDto> GetStorageUsageAsync(Guid ownerId, CancellationToken cancellationToken = default);
}
