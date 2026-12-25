using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Storage;
using CloudVault.Application.Trash.DTOs;
using CloudVault.Application.Trash.Interfaces;
using CloudVault.Domain.Common;
using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Domain.ValueObjects;
using CloudVault.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CloudVault.Infrastructure.Services;

public sealed class MaintenanceOptions
{
    public const string SectionName = "Maintenance";

    public bool Enabled { get; init; } = true;
    public int CleanupIntervalMinutes { get; init; } = 60;
    public int TrashRetentionDays { get; init; } = DomainConstants.DefaultTrashRetentionDays;
}

internal sealed partial class TrashService : ITrashService
{
    private readonly CloudVaultDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly MaintenanceOptions _maintenanceOptions;
    private readonly ILogger<TrashService> _logger;

    public TrashService(
        CloudVaultDbContext dbContext,
        IFileStorage fileStorage,
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService currentUserService,
        IOptions<MaintenanceOptions> maintenanceOptions,
        ILogger<TrashService> logger)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
        _maintenanceOptions = maintenanceOptions.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TrashItemDto>> ListAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        var retention = TimeSpan.FromDays(Math.Max(1, _maintenanceOptions.TrashRetentionDays));

        var deletedFolders = await _dbContext.Folders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedAtUtc != null)
            .Select(f => new TrashItemDto(
                f.Id,
                TargetEntityType.Folder,
                f.Name,
                null,
                null,
                null,
                f.DeletedAtUtc!.Value,
                f.DeletedAtUtc!.Value.Add(retention),
                f.DeletedBatchId))
            .ToListAsync(cancellationToken);

        var deletedFiles = await _dbContext.Files
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedAtUtc != null)
            .Select(f => new TrashItemDto(
                f.Id,
                TargetEntityType.File,
                f.OriginalName,
                f.SizeBytes,
                f.Category,
                f.ContentType,
                f.DeletedAtUtc!.Value,
                f.DeletedAtUtc!.Value.Add(retention),
                f.DeletedBatchId))
            .ToListAsync(cancellationToken);

        return deletedFolders
            .Concat(deletedFiles)
            .OrderByDescending(i => i.DeletedAtUtc)
            .ToList();
    }

    public async Task<RestoreTrashResult> RestoreAsync(Guid ownerId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;

        var file = await _dbContext.Files
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == itemId && f.OwnerId == ownerId && f.IsDeleted, cancellationToken);

        if (file is not null)
        {
            var overrideFolder = false;
            if (file.FolderId.HasValue)
            {
                var parentActive = await _dbContext.Folders
                    .AsNoTracking()
                    .AnyAsync(f => f.Id == file.FolderId.Value && f.OwnerId == ownerId, cancellationToken);

                if (!parentActive)
                {
                    overrideFolder = true;
                }
            }

            file.Restore(now, newFolderId: null, overrideFolder: overrideFolder);
            _dbContext.FileActivities.Add(FileActivity.Create(
                ownerId,
                FileActivityType.Restored,
                TargetEntityType.File,
                file.Id,
                file.OriginalName,
                now,
                ipAddress: _currentUserService.IpAddress));

            await _dbContext.SaveChangesAsync(cancellationToken);
            return new RestoreTrashResult(RestoredFolders: 0, RestoredFiles: 1);
        }

        var folder = await _dbContext.Folders
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == itemId && f.OwnerId == ownerId && f.IsDeleted, cancellationToken)
            ?? throw new NotFoundAppException("Trash item not found.", "trash_item_not_found");

        var batchId = folder.DeletedBatchId;
        List<Folder> foldersToRestore;
        List<FileItem> filesToRestore;

        if (batchId.HasValue)
        {
            foldersToRestore = await _dbContext.Folders
                .IgnoreQueryFilters()
                .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedBatchId == batchId.Value)
                .ToListAsync(cancellationToken);

            filesToRestore = await _dbContext.Files
                .IgnoreQueryFilters()
                .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedBatchId == batchId.Value)
                .ToListAsync(cancellationToken);
        }
        else
        {
            foldersToRestore = [folder];
            filesToRestore = [];
        }

        var restoringFolderIds = foldersToRestore.Select(f => f.Id).ToHashSet();

        // Check whether the root folder's parent is active or also being restored; otherwise move to root.
        var overrideRootParent = false;
        if (folder.ParentFolderId.HasValue && !restoringFolderIds.Contains(folder.ParentFolderId.Value))
        {
            var parentActive = await _dbContext.Folders
                .AsNoTracking()
                .AnyAsync(f => f.Id == folder.ParentFolderId.Value && f.OwnerId == ownerId, cancellationToken);

            if (!parentActive)
            {
                overrideRootParent = true;
            }
        }

        var targetParentForConflictCheck = overrideRootParent ? null : folder.ParentFolderId;
        var conflictExists = await _dbContext.Folders
            .AsNoTracking()
            .AnyAsync(f =>
                f.OwnerId == ownerId &&
                f.ParentFolderId == targetParentForConflictCheck &&
                f.NormalizedName == folder.NormalizedName,
                cancellationToken);

        if (conflictExists)
        {
            throw new ConflictAppException(
                "Cannot restore folder because an active folder with the same name already exists in the destination.",
                "folder_name_exists");
        }

        foreach (var f in foldersToRestore)
        {
            var shouldOverride = f.Id == folder.Id && overrideRootParent;
            f.Restore(now, newParentFolderId: null, overrideParent: shouldOverride);
        }

        foreach (var fi in filesToRestore)
        {
            var parentWillBeActive = !fi.FolderId.HasValue || restoringFolderIds.Contains(fi.FolderId.Value);
            if (!parentWillBeActive)
            {
                parentWillBeActive = await _dbContext.Folders
                    .AsNoTracking()
                    .AnyAsync(f => f.Id == fi.FolderId!.Value && f.OwnerId == ownerId, cancellationToken);
            }

            fi.Restore(now, newFolderId: null, overrideFolder: !parentWillBeActive);
        }

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.FolderRestored,
            TargetEntityType.Folder,
            folder.Id,
            folder.Name,
            now,
            details: $"Restored {foldersToRestore.Count} folder(s) and {filesToRestore.Count} file(s).",
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new RestoreTrashResult(foldersToRestore.Count, filesToRestore.Count);
    }

    public async Task<EmptyTrashResult> PermanentlyDeleteAsync(Guid ownerId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var file = await _dbContext.Files
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == itemId && f.OwnerId == ownerId && f.IsDeleted, cancellationToken);

        if (file is not null)
        {
            return await DeleteItemsPermanentlyAsync(ownerId, [file], [], cancellationToken);
        }

        var rootFolder = await _dbContext.Folders
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == itemId && f.OwnerId == ownerId && f.IsDeleted, cancellationToken)
            ?? throw new NotFoundAppException("Trash item not found.", "trash_item_not_found");

        var allDeletedFolders = await _dbContext.Folders
            .IgnoreQueryFilters()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .ToListAsync(cancellationToken);

        var childrenLookup = allDeletedFolders.ToLookup(f => f.ParentFolderId);
        var foldersToDelete = new List<Folder>();
        var folderIds = new HashSet<Guid>();
        var queue = new Queue<Folder>();
        queue.Enqueue(rootFolder);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!folderIds.Add(current.Id))
            {
                continue;
            }

            foldersToDelete.Add(current);
            foreach (var child in childrenLookup[current.Id])
            {
                queue.Enqueue(child);
            }
        }

        var filesToDelete = await _dbContext.Files
            .IgnoreQueryFilters()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.FolderId.HasValue && folderIds.Contains(f.FolderId.Value))
            .ToListAsync(cancellationToken);

        return await DeleteItemsPermanentlyAsync(ownerId, filesToDelete, foldersToDelete, cancellationToken);
    }

    public async Task<EmptyTrashResult> EmptyTrashAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        var deletedFiles = await _dbContext.Files
            .IgnoreQueryFilters()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .ToListAsync(cancellationToken);

        var deletedFolders = await _dbContext.Folders
            .IgnoreQueryFilters()
            .Where(f => f.OwnerId == ownerId && f.IsDeleted)
            .ToListAsync(cancellationToken);

        if (deletedFiles.Count == 0 && deletedFolders.Count == 0)
        {
            return new EmptyTrashResult(0, 0, 0);
        }

        return await DeleteItemsPermanentlyAsync(ownerId, deletedFiles, deletedFolders, cancellationToken);
    }

    public async Task<EmptyTrashResult> CleanupExpiredTrashAsync(CancellationToken cancellationToken = default)
    {
        var cutoffUtc = _dateTimeProvider.UtcNow.AddDays(-Math.Max(1, _maintenanceOptions.TrashRetentionDays));

        var expiredOwnerIds = await _dbContext.Files
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.IsDeleted && f.DeletedAtUtc != null && f.DeletedAtUtc <= cutoffUtc)
            .Select(f => f.OwnerId)
            .Union(_dbContext.Folders
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(f => f.IsDeleted && f.DeletedAtUtc != null && f.DeletedAtUtc <= cutoffUtc)
                .Select(f => f.OwnerId))
            .ToListAsync(cancellationToken);

        var totalFolders = 0;
        var totalFiles = 0;
        long totalReclaimed = 0;

        foreach (var ownerId in expiredOwnerIds)
        {
            var expiredFiles = await _dbContext.Files
                .IgnoreQueryFilters()
                .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedAtUtc != null && f.DeletedAtUtc <= cutoffUtc)
                .ToListAsync(cancellationToken);

            var expiredFolders = await _dbContext.Folders
                .IgnoreQueryFilters()
                .Where(f => f.OwnerId == ownerId && f.IsDeleted && f.DeletedAtUtc != null && f.DeletedAtUtc <= cutoffUtc)
                .ToListAsync(cancellationToken);

            var expiredFolderIds = expiredFolders.Select(f => f.Id).ToHashSet();

            // Do not delete a folder if it still has non-expired children or files referencing it.
            var protectedFolderIds = await _dbContext.Files
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(f => f.OwnerId == ownerId && f.FolderId.HasValue && expiredFolderIds.Contains(f.FolderId.Value) &&
                    (!f.IsDeleted || f.DeletedAtUtc == null || f.DeletedAtUtc > cutoffUtc))
                .Select(f => f.FolderId!.Value)
                .ToHashSetAsync(cancellationToken);

            var safeFolders = expiredFolders.Where(f => !protectedFolderIds.Contains(f.Id)).ToList();

            var result = await DeleteItemsPermanentlyAsync(ownerId, expiredFiles, safeFolders, cancellationToken);
            totalFolders += result.DeletedFolders;
            totalFiles += result.DeletedFiles;
            totalReclaimed += result.ReclaimedBytes;
        }

        if (totalFiles > 0 || totalFolders > 0)
        {
            LogExpiredTrashCleaned(_logger, totalFolders, totalFiles, totalReclaimed);
        }

        return new EmptyTrashResult(totalFolders, totalFiles, totalReclaimed);
    }

    private async Task<EmptyTrashResult> DeleteItemsPermanentlyAsync(
        Guid ownerId,
        List<FileItem> files,
        List<Folder> folders,
        CancellationToken cancellationToken)
    {
        var now = _dateTimeProvider.UtcNow;
        var storageKeysToDelete = files.Select(f => f.StorageKey).ToArray();
        var reclaimedBytes = files.Sum(f => f.SizeBytes);

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            if (files.Count > 0)
            {
                var fileIds = files.Select(f => f.Id).ToArray();
                var shares = await _dbContext.FileShares
                    .IgnoreQueryFilters()
                    .Where(s => fileIds.Contains(s.FileItemId))
                    .ToListAsync(cancellationToken);

                if (shares.Count > 0)
                {
                    _dbContext.FileShares.RemoveRange(shares);
                }

                _dbContext.Files.RemoveRange(files);

                var quota = await _dbContext.UserStorageQuotas
                    .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken);

                quota?.Release(reclaimedBytes, now);

                foreach (var file in files)
                {
                    _dbContext.FileActivities.Add(FileActivity.Create(
                        ownerId,
                        FileActivityType.PermanentlyDeleted,
                        TargetEntityType.File,
                        file.Id,
                        file.OriginalName,
                        now,
                        details: $"Released {file.SizeBytes} bytes",
                        ipAddress: _currentUserService.IpAddress));
                }

                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            if (folders.Count > 0)
            {
                // Delete folders leaf-first so SQL Server's Restrict self-FK is always satisfied.
                var remaining = folders.ToDictionary(f => f.Id);
                while (remaining.Count > 0)
                {
                    var parentIdsInRemaining = remaining.Values
                        .Where(f => f.ParentFolderId.HasValue && remaining.ContainsKey(f.ParentFolderId.Value))
                        .Select(f => f.ParentFolderId!.Value)
                        .ToHashSet();

                    var leaves = remaining.Values
                        .Where(f => !parentIdsInRemaining.Contains(f.Id))
                        .ToList();

                    if (leaves.Count == 0)
                    {
                        break;
                    }

                    _dbContext.Folders.RemoveRange(leaves);
                    await _dbContext.SaveChangesAsync(cancellationToken);

                    foreach (var leaf in leaves)
                    {
                        remaining.Remove(leaf.Id);
                    }
                }
            }

            await transaction.CommitAsync(cancellationToken);
        });

        // Delete physical blobs after DB transaction commits to prevent dangling metadata pointing to deleted blobs.
        foreach (var key in storageKeysToDelete)
        {
            await TryDeleteBlobAsync(key);
        }

        return new EmptyTrashResult(folders.Count, files.Count, reclaimedBytes);
    }

    private async Task TryDeleteBlobAsync(StorageKey key)
    {
        try
        {
            await _fileStorage.DeleteAsync(key, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogBlobDeleteFailed(_logger, ex, key.Value);
        }
    }

    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Cleaned up expired trash: {FolderCount} folders, {FileCount} files, {ReclaimedBytes} bytes reclaimed.")]
    private static partial void LogExpiredTrashCleaned(ILogger logger, int folderCount, int fileCount, long reclaimedBytes);

    [LoggerMessage(EventId = 5002, Level = LogLevel.Warning, Message = "Failed to delete physical blob '{StorageKey}' after permanent trash deletion.")]
    private static partial void LogBlobDeleteFailed(ILogger logger, Exception exception, string storageKey);
}
