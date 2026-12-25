using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Dashboard.DTOs;
using CloudVault.Application.Dashboard.Interfaces;
using CloudVault.Application.Files.DTOs;
using CloudVault.Domain.Common;
using CloudVault.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CloudVault.Infrastructure.Services;

internal sealed class DashboardService : IDashboardService
{
    private readonly CloudVaultDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;

    public DashboardService(CloudVaultDbContext dbContext, IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;

        var quota = await _dbContext.UserStorageQuotas
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken);

        var quotaBytes = quota?.QuotaBytes ?? DomainConstants.DefaultStorageQuotaBytes;
        var usedBytes = quota?.UsedBytes ?? 0;
        var availableBytes = Math.Max(0, quotaBytes - usedBytes);
        var usagePercentage = quotaBytes <= 0 ? 100d : Math.Min(100d, Math.Round((double)usedBytes / quotaBytes * 100d, 2));

        var totalFiles = await _dbContext.Files
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId, cancellationToken);

        var totalFolders = await _dbContext.Folders
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId, cancellationToken);

        var starredFiles = await _dbContext.Files
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId && f.IsStarred, cancellationToken);

        var starredFolders = await _dbContext.Folders
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId && f.IsStarred, cancellationToken);

        var activeSharesCount = await _dbContext.FileShares
            .AsNoTracking()
            .CountAsync(s =>
                s.OwnerId == ownerId &&
                !s.IsRevoked &&
                (s.ExpiresAtUtc == null || s.ExpiresAtUtc > now) &&
                (s.MaxAccessCount == null || s.AccessCount < s.MaxAccessCount),
                cancellationToken);

        var trashedFilesCount = await _dbContext.Files
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId && f.IsDeleted, cancellationToken);

        var trashedFoldersCount = await _dbContext.Folders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId && f.IsDeleted, cancellationToken);

        var recentFiles = await _dbContext.Files
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId)
            .OrderByDescending(f => f.CreatedAtUtc)
            .Take(10)
            .Select(f => new FileItemDto(
                f.Id,
                f.OriginalName,
                f.Extension,
                f.ContentType,
                f.Category,
                f.SizeBytes,
                f.Checksum,
                f.FolderId,
                f.IsStarred,
                f.CreatedAtUtc,
                f.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        var breakdown = await GetCategoryBreakdownAsync(ownerId, cancellationToken);

        return new DashboardSummaryDto(
            usedBytes,
            quotaBytes,
            availableBytes,
            usagePercentage,
            totalFiles,
            totalFolders,
            starredFiles + starredFolders,
            activeSharesCount,
            trashedFilesCount + trashedFoldersCount,
            recentFiles,
            breakdown);
    }

    public async Task<StorageUsageDto> GetStorageUsageAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        var quota = await _dbContext.UserStorageQuotas
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken);

        var quotaBytes = quota?.QuotaBytes ?? DomainConstants.DefaultStorageQuotaBytes;
        var usedBytes = quota?.UsedBytes ?? 0;
        var availableBytes = Math.Max(0, quotaBytes - usedBytes);
        var usagePercentage = quotaBytes <= 0 ? 100d : Math.Min(100d, Math.Round((double)usedBytes / quotaBytes * 100d, 2));

        var trashBytes = await _dbContext.Files
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0L;

        var totalFiles = await _dbContext.Files
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId, cancellationToken);

        var totalFolders = await _dbContext.Folders
            .AsNoTracking()
            .CountAsync(f => f.OwnerId == ownerId, cancellationToken);

        var byCategory = await GetCategoryBreakdownAsync(ownerId, cancellationToken);

        return new StorageUsageDto(
            usedBytes,
            quotaBytes,
            availableBytes,
            usagePercentage,
            trashBytes,
            totalFiles,
            totalFolders,
            byCategory);
    }

    private async Task<IReadOnlyList<CategoryUsageDto>> GetCategoryBreakdownAsync(
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var grouped = await _dbContext.Files
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId)
            .GroupBy(f => f.Category)
            .Select(g => new
            {
                Category = g.Key,
                FileCount = g.Count(),
                TotalBytes = g.Sum(f => f.SizeBytes)
            })
            .ToListAsync(cancellationToken);

        return grouped
            .OrderByDescending(c => c.TotalBytes)
            .Select(c => new CategoryUsageDto(c.Category, c.FileCount, c.TotalBytes))
            .ToList();
    }
}
