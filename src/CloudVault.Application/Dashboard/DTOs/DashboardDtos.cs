using CloudVault.Application.Files.DTOs;
using CloudVault.Domain.Enums;

namespace CloudVault.Application.Dashboard.DTOs;

public sealed record CategoryUsageDto(
    FileCategory Category,
    int FileCount,
    long TotalBytes);

public sealed record DashboardSummaryDto(
    long UsedBytes,
    long QuotaBytes,
    long AvailableBytes,
    double UsagePercentage,
    int TotalFiles,
    int TotalFolders,
    int StarredCount,
    int ActiveSharesCount,
    int TrashCount,
    IReadOnlyList<FileItemDto> RecentFiles,
    IReadOnlyList<CategoryUsageDto> CategoryBreakdown);

public sealed record StorageUsageDto(
    long UsedBytes,
    long QuotaBytes,
    long AvailableBytes,
    double UsagePercentage,
    long TrashBytes,
    int TotalFiles,
    int TotalFolders,
    IReadOnlyList<CategoryUsageDto> ByCategory);
