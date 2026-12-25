using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Folders.DTOs;
using CloudVault.Application.Folders.Interfaces;
using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CloudVault.Infrastructure.Services;

internal sealed partial class FolderService : IFolderService
{
    private readonly CloudVaultDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<FolderService> _logger;

    public FolderService(
        CloudVaultDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService currentUserService,
        ILogger<FolderService> logger)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<FolderDto> CreateAsync(
        Guid ownerId,
        CreateFolderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ParentFolderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, request.ParentFolderId.Value, cancellationToken);
        }

        var now = _dateTimeProvider.UtcNow;
        var folder = Folder.Create(request.Name, ownerId, request.ParentFolderId, now);

        await EnsureNoDuplicateSiblingNameAsync(
            ownerId,
            request.ParentFolderId,
            folder.NormalizedName,
            excludeFolderId: null,
            cancellationToken);

        _dbContext.Folders.Add(folder);
        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.FolderCreated,
            TargetEntityType.Folder,
            folder.Id,
            folder.Name,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        LogFolderCreated(_logger, folder.Id, ownerId);

        return new FolderDto(
            folder.Id,
            folder.Name,
            folder.ParentFolderId,
            folder.IsStarred,
            folder.CreatedAtUtc,
            folder.UpdatedAtUtc,
            SubFolderCount: 0,
            FileCount: 0);
    }

    public async Task<IReadOnlyList<FolderDto>> ListAsync(
        Guid ownerId,
        Guid? parentFolderId,
        bool? starredOnly = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var q = _dbContext.Folders
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId);

        var hasGlobalFilter = !string.IsNullOrWhiteSpace(search) || starredOnly == true;

        if (parentFolderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, parentFolderId.Value, cancellationToken);
            q = q.Where(f => f.ParentFolderId == parentFolderId.Value);
        }
        else if (!hasGlobalFilter)
        {
            q = q.Where(f => f.ParentFolderId == null);
        }

        if (starredOnly == true)
        {
            q = q.Where(f => f.IsStarred);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            q = q.Where(f => f.NormalizedName.Contains(term));
        }

        return await ProjectFolderDtosAsync(q, cancellationToken);
    }

    public async Task<FolderDetailsDto> GetByIdAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken = default)
    {
        var allUserFolders = await _dbContext.Folders
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId)
            .Select(f => new FolderHierarchyNode(f.Id, f.Name, f.ParentFolderId))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        if (!allUserFolders.ContainsKey(folderId))
        {
            throw new NotFoundAppException("Folder not found.", "folder_not_found");
        }

        var folder = await _dbContext.Folders
            .AsNoTracking()
            .FirstAsync(f => f.Id == folderId && f.OwnerId == ownerId, cancellationToken);

        var breadcrumbs = BuildBreadcrumbs(folderId, allUserFolders);

        var subFolders = await ProjectFolderDtosAsync(
            _dbContext.Folders
                .AsNoTracking()
                .Where(f => f.OwnerId == ownerId && f.ParentFolderId == folderId),
            cancellationToken);

        var files = await _dbContext.Files
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId && f.FolderId == folderId)
            .OrderBy(f => f.NormalizedName)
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

        return new FolderDetailsDto(
            folder.Id,
            folder.Name,
            folder.ParentFolderId,
            folder.IsStarred,
            folder.CreatedAtUtc,
            folder.UpdatedAtUtc,
            breadcrumbs,
            subFolders,
            files);
    }

    public async Task<FolderDto> RenameAsync(
        Guid ownerId,
        Guid folderId,
        UpdateFolderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var folder = await GetOwnedFolderForUpdateAsync(ownerId, folderId, cancellationToken);
        var previousName = folder.Name;
        var now = _dateTimeProvider.UtcNow;

        folder.Rename(request.Name, now);

        await EnsureNoDuplicateSiblingNameAsync(
            ownerId,
            folder.ParentFolderId,
            folder.NormalizedName,
            excludeFolderId: folder.Id,
            cancellationToken);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.FolderRenamed,
            TargetEntityType.Folder,
            folder.Id,
            folder.Name,
            now,
            details: $"Renamed from '{previousName}'",
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await ToFolderDtoAsync(folder, cancellationToken);
    }

    public async Task<FolderDto> MoveAsync(
        Guid ownerId,
        Guid folderId,
        MoveFolderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var folder = await GetOwnedFolderForUpdateAsync(ownerId, folderId, cancellationToken);

        var ancestorIds = new HashSet<Guid>();
        if (request.TargetParentFolderId.HasValue)
        {
            var hierarchy = await _dbContext.Folders
                .AsNoTracking()
                .Where(f => f.OwnerId == ownerId)
                .Select(f => new FolderHierarchyNode(f.Id, f.Name, f.ParentFolderId))
                .ToDictionaryAsync(f => f.Id, cancellationToken);

            if (!hierarchy.ContainsKey(request.TargetParentFolderId.Value))
            {
                throw new NotFoundAppException("Target parent folder not found.", "folder_not_found");
            }

            // Collect all ancestors of target parent to enforce cycle-free move inside Domain.
            var cursor = request.TargetParentFolderId;
            while (cursor.HasValue && ancestorIds.Add(cursor.Value))
            {
                cursor = hierarchy.TryGetValue(cursor.Value, out var node)
                    ? node.ParentFolderId
                    : null;
            }
        }

        var now = _dateTimeProvider.UtcNow;
        folder.MoveTo(request.TargetParentFolderId, ancestorIds, now);

        await EnsureNoDuplicateSiblingNameAsync(
            ownerId,
            request.TargetParentFolderId,
            folder.NormalizedName,
            excludeFolderId: folder.Id,
            cancellationToken);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.FolderMoved,
            TargetEntityType.Folder,
            folder.Id,
            folder.Name,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await ToFolderDtoAsync(folder, cancellationToken);
    }

    public async Task<FolderDto> SetStarredAsync(
        Guid ownerId,
        Guid folderId,
        SetStarredRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var folder = await GetOwnedFolderForUpdateAsync(ownerId, folderId, cancellationToken);
        folder.SetStarred(request.IsStarred, _dateTimeProvider.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await ToFolderDtoAsync(folder, cancellationToken);
    }

    public async Task SoftDeleteAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken = default)
    {
        var allUserFolders = await _dbContext.Folders
            .Where(f => f.OwnerId == ownerId)
            .ToListAsync(cancellationToken);

        var rootFolder = allUserFolders.FirstOrDefault(f => f.Id == folderId)
            ?? throw new NotFoundAppException("Folder not found.", "folder_not_found");

        // BFS to collect target folder and all non-deleted descendant subfolders.
        var childrenLookup = allUserFolders.ToLookup(f => f.ParentFolderId);
        var foldersToDelete = new List<Folder>();
        var folderIdsToDelete = new HashSet<Guid>();
        var queue = new Queue<Folder>();
        queue.Enqueue(rootFolder);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!folderIdsToDelete.Add(current.Id))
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
            .Where(f => f.OwnerId == ownerId && f.FolderId.HasValue && folderIdsToDelete.Contains(f.FolderId.Value))
            .ToListAsync(cancellationToken);

        var now = _dateTimeProvider.UtcNow;
        var batchId = Guid.NewGuid();

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            foreach (var folder in foldersToDelete)
            {
                folder.SoftDelete(ownerId, batchId, now);
            }

            foreach (var file in filesToDelete)
            {
                file.SoftDelete(ownerId, batchId, now);
            }

            _dbContext.FileActivities.Add(FileActivity.Create(
                ownerId,
                FileActivityType.FolderDeleted,
                TargetEntityType.Folder,
                rootFolder.Id,
                rootFolder.Name,
                now,
                details: $"Deleted {foldersToDelete.Count} folder(s) and {filesToDelete.Count} file(s) in batch {batchId:N}.",
                ipAddress: _currentUserService.IpAddress));

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });

        LogFolderSoftDeleted(_logger, folderId, ownerId, foldersToDelete.Count, filesToDelete.Count);
    }

    private async Task<Folder> GetOwnedFolderForUpdateAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken) =>
        await _dbContext.Folders
            .FirstOrDefaultAsync(f => f.Id == folderId && f.OwnerId == ownerId, cancellationToken)
        ?? throw new NotFoundAppException("Folder not found.", "folder_not_found");

    private async Task EnsureFolderOwnedByUserAsync(
        Guid ownerId,
        Guid folderId,
        CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Folders
            .AsNoTracking()
            .AnyAsync(f => f.Id == folderId && f.OwnerId == ownerId, cancellationToken);

        if (!exists)
        {
            throw new NotFoundAppException("Folder not found.", "folder_not_found");
        }
    }

    private async Task EnsureNoDuplicateSiblingNameAsync(
        Guid ownerId,
        Guid? parentFolderId,
        string normalizedName,
        Guid? excludeFolderId,
        CancellationToken cancellationToken)
    {
        var duplicateExists = await _dbContext.Folders
            .AsNoTracking()
            .AnyAsync(f =>
                f.OwnerId == ownerId &&
                f.ParentFolderId == parentFolderId &&
                f.NormalizedName == normalizedName &&
                (!excludeFolderId.HasValue || f.Id != excludeFolderId.Value),
                cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictAppException(
                "A folder with the same name already exists in this location.",
                "folder_name_exists");
        }
    }

    private async Task<IReadOnlyList<FolderDto>> ProjectFolderDtosAsync(
        IQueryable<Folder> query,
        CancellationToken cancellationToken)
    {
        var folders = await query
            .OrderBy(f => f.NormalizedName)
            .Select(f => new
            {
                f.Id,
                f.Name,
                f.ParentFolderId,
                f.IsStarred,
                f.CreatedAtUtc,
                f.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (folders.Count == 0)
        {
            return [];
        }

        var folderIds = folders.Select(f => f.Id).ToArray();

        var subFolderCounts = await _dbContext.Folders
            .AsNoTracking()
            .Where(f => f.ParentFolderId.HasValue && folderIds.Contains(f.ParentFolderId.Value))
            .GroupBy(f => f.ParentFolderId!.Value)
            .Select(g => new { FolderId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.FolderId, x => x.Count, cancellationToken);

        var fileCounts = await _dbContext.Files
            .AsNoTracking()
            .Where(f => f.FolderId.HasValue && folderIds.Contains(f.FolderId.Value))
            .GroupBy(f => f.FolderId!.Value)
            .Select(g => new { FolderId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.FolderId, x => x.Count, cancellationToken);

        return folders
            .Select(f => new FolderDto(
                f.Id,
                f.Name,
                f.ParentFolderId,
                f.IsStarred,
                f.CreatedAtUtc,
                f.UpdatedAtUtc,
                subFolderCounts.GetValueOrDefault(f.Id),
                fileCounts.GetValueOrDefault(f.Id)))
            .ToList();
    }

    private async Task<FolderDto> ToFolderDtoAsync(Folder folder, CancellationToken cancellationToken)
    {
        var subFolderCount = await _dbContext.Folders
            .AsNoTracking()
            .CountAsync(f => f.ParentFolderId == folder.Id, cancellationToken);

        var fileCount = await _dbContext.Files
            .AsNoTracking()
            .CountAsync(f => f.FolderId == folder.Id, cancellationToken);

        return new FolderDto(
            folder.Id,
            folder.Name,
            folder.ParentFolderId,
            folder.IsStarred,
            folder.CreatedAtUtc,
            folder.UpdatedAtUtc,
            subFolderCount,
            fileCount);
    }

    private static List<BreadcrumbItemDto> BuildBreadcrumbs(
        Guid folderId,
        IReadOnlyDictionary<Guid, FolderHierarchyNode> hierarchy)
    {
        var breadcrumbs = new List<BreadcrumbItemDto>();
        var visited = new HashSet<Guid>();
        Guid? cursor = folderId;

        while (cursor.HasValue && visited.Add(cursor.Value) && hierarchy.TryGetValue(cursor.Value, out var node))
        {
            breadcrumbs.Add(new BreadcrumbItemDto(node.Id, node.Name));
            cursor = node.ParentFolderId;
        }

        breadcrumbs.Reverse();
        return breadcrumbs;
    }

    private sealed record FolderHierarchyNode(Guid Id, string Name, Guid? ParentFolderId);

    [LoggerMessage(EventId = 4101, Level = LogLevel.Information, Message = "Created folder {FolderId} for user {OwnerId}.")]
    private static partial void LogFolderCreated(ILogger logger, Guid folderId, Guid ownerId);

    [LoggerMessage(EventId = 4102, Level = LogLevel.Information, Message = "Soft-deleted folder {FolderId} for user {OwnerId} ({FolderCount} folders, {FileCount} files).")]
    private static partial void LogFolderSoftDeleted(ILogger logger, Guid folderId, Guid ownerId, int folderCount, int fileCount);
}
