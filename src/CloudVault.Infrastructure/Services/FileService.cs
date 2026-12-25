using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Common.Models;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Files.Interfaces;
using CloudVault.Application.Storage;
using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;
using CloudVault.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CloudVault.Infrastructure.Services;

internal sealed partial class FileService : IFileService
{
    private readonly CloudVaultDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly IFileValidationService _validationService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<FileService> _logger;

    public FileService(
        CloudVaultDbContext dbContext,
        IFileStorage fileStorage,
        IFileValidationService validationService,
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService currentUserService,
        ILogger<FileService> logger)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _validationService = validationService;
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<FileItemDto> UploadAsync(
        Guid ownerId,
        Guid? folderId,
        UploadFileInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (folderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, folderId.Value, cancellationToken);
        }

        var validation = await _validationService.ValidateAsync(
            input.OriginalFileName,
            input.DeclaredSizeBytes,
            input.Content,
            cancellationToken);

        if (input.DeclaredSizeBytes.HasValue && input.DeclaredSizeBytes.Value > 0)
        {
            var quotaPreview = await GetOrCreateQuotaAsync(ownerId, cancellationToken);
            quotaPreview.EnsureCanReserve(input.DeclaredSizeBytes.Value);
        }

        var now = _dateTimeProvider.UtcNow;
        var storedName = _validationService.GenerateStoredFileName();
        var storageKey = StorageKey.CreateForUser(ownerId, now, storedName);

        var saved = await _fileStorage.SaveAsync(
            input.Content,
            storageKey,
            _validationService.MaxFileSizeBytes,
            cancellationToken);

        try
        {
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            FileItem? entity = null;

            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

                var quota = await _dbContext.UserStorageQuotas
                    .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken);

                if (quota is null)
                {
                    quota = UserStorageQuota.CreateDefault(ownerId, now);
                    _dbContext.UserStorageQuotas.Add(quota);
                }

                quota.Reserve(saved.SizeBytes, now);

                entity = FileItem.Create(
                    validation.SafeOriginalName,
                    storedName,
                    validation.DetectedContentType,
                    saved.SizeBytes,
                    _fileStorage.Provider,
                    storageKey,
                    saved.ChecksumSha256,
                    folderId,
                    ownerId,
                    now);

                _dbContext.Files.Add(entity);
                _dbContext.FileActivities.Add(FileActivity.Create(
                    ownerId,
                    FileActivityType.Uploaded,
                    TargetEntityType.File,
                    entity.Id,
                    entity.OriginalName,
                    now,
                    details: $"Size: {entity.SizeBytes} bytes",
                    ipAddress: _currentUserService.IpAddress));

                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });

            LogFileUploaded(_logger, entity!.Id, ownerId, saved.SizeBytes);
            return ToDto(entity!);
        }
        catch (DbUpdateConcurrencyException)
        {
            await TryCleanupBlobAsync(storageKey);
            throw new ConflictAppException(
                "Storage quota was updated concurrently. Please retry the upload.",
                "concurrency_conflict");
        }
        catch
        {
            // Never leave an orphaned file blob on disk if database persistence fails.
            await TryCleanupBlobAsync(storageKey);
            throw;
        }
    }

    public async Task<BatchUploadResult> UploadManyAsync(
        Guid ownerId,
        Guid? folderId,
        IReadOnlyList<UploadFileInput> inputs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        if (inputs.Count == 0)
        {
            throw new ValidationAppException("files", "At least one file is required.");
        }

        if (folderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, folderId.Value, cancellationToken);
        }

        var uploaded = new List<FileItemDto>(inputs.Count);
        var failed = new List<FileUploadError>();

        foreach (var input in inputs)
        {
            try
            {
                var dto = await UploadAsync(ownerId, folderId, input, cancellationToken);
                uploaded.Add(dto);
            }
            catch (ValidationAppException ex)
            {
                var message = ex.Errors.Values.SelectMany(v => v).FirstOrDefault() ?? ex.Message;
                failed.Add(new FileUploadError(input.OriginalFileName, ex.Code, message));
            }
            catch (AppException ex)
            {
                failed.Add(new FileUploadError(input.OriginalFileName, ex.Code, ex.Message));
            }
            catch (DomainException ex)
            {
                failed.Add(new FileUploadError(input.OriginalFileName, ex.Code, ex.Message));
            }
        }

        return new BatchUploadResult(uploaded, failed);
    }

    public async Task<PagedResult<FileItemDto>> ListAsync(
        Guid ownerId,
        FileListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var q = _dbContext.Files
            .AsNoTracking()
            .Where(f => f.OwnerId == ownerId);

        var hasGlobalFilter =
            !string.IsNullOrWhiteSpace(query.Search) ||
            query.Category.HasValue ||
            query.StarredOnly == true ||
            query.RecentOnly == true;

        if (query.FolderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, query.FolderId.Value, cancellationToken);
            q = q.Where(f => f.FolderId == query.FolderId.Value);
        }
        else if (!hasGlobalFilter)
        {
            q = q.Where(f => f.FolderId == null);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToUpperInvariant();
            q = q.Where(f => f.NormalizedName.Contains(term));
        }

        if (query.Category.HasValue)
        {
            q = q.Where(f => f.Category == query.Category.Value);
        }

        if (query.StarredOnly == true)
        {
            q = q.Where(f => f.IsStarred);
        }

        var totalCount = await q.CountAsync(cancellationToken);

        q = (query.SortBy.ToLowerInvariant(), query.SortDescending) switch
        {
            ("name", true) => q.OrderByDescending(f => f.NormalizedName),
            ("name", false) => q.OrderBy(f => f.NormalizedName),
            ("size", true) => q.OrderByDescending(f => f.SizeBytes),
            ("size", false) => q.OrderBy(f => f.SizeBytes),
            ("updatedat", true) => q.OrderByDescending(f => f.UpdatedAtUtc),
            ("updatedat", false) => q.OrderBy(f => f.UpdatedAtUtc),
            (_, true) => q.OrderByDescending(f => f.CreatedAtUtc),
            (_, false) => q.OrderBy(f => f.CreatedAtUtc)
        };

        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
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

        return new PagedResult<FileItemDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<FileItemDto> GetByIdAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var file = await _dbContext.Files
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == ownerId, cancellationToken)
            ?? throw new NotFoundAppException("File not found.", "file_not_found");

        return ToDto(file);
    }

    public async Task<FileDownloadResult> DownloadAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var file = await _dbContext.Files
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == ownerId, cancellationToken)
            ?? throw new NotFoundAppException("File not found.", "file_not_found");

        var stream = await _fileStorage.OpenReadAsync(file.StorageKey, cancellationToken);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.Downloaded,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            _dateTimeProvider.UtcNow,
            ipAddress: _currentUserService.IpAddress));
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new FileDownloadResult(stream, file.OriginalName, file.ContentType, file.SizeBytes, file.Checksum);
    }

    public async Task<FileItemDto> RenameAsync(
        Guid ownerId,
        Guid fileId,
        RenameFileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var file = await GetOwnedFileForUpdateAsync(ownerId, fileId, cancellationToken);
        var validation = _validationService.ValidateMetadata(request.Name, declaredSizeBytes: null);

        var now = _dateTimeProvider.UtcNow;
        var previousName = file.OriginalName;
        file.Rename(validation.SafeOriginalName, now);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.Renamed,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            now,
            details: $"Renamed from '{previousName}'",
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(file);
    }

    public async Task<FileItemDto> MoveAsync(
        Guid ownerId,
        Guid fileId,
        MoveFileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var file = await GetOwnedFileForUpdateAsync(ownerId, fileId, cancellationToken);

        if (request.TargetFolderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, request.TargetFolderId.Value, cancellationToken);
        }

        var now = _dateTimeProvider.UtcNow;
        file.MoveTo(request.TargetFolderId, now);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.Moved,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(file);
    }

    public async Task<FileItemDto> CopyAsync(
        Guid ownerId,
        Guid fileId,
        CopyFileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var source = await _dbContext.Files
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == ownerId, cancellationToken)
            ?? throw new NotFoundAppException("File not found.", "file_not_found");

        if (request.TargetFolderId.HasValue)
        {
            await EnsureFolderOwnedByUserAsync(ownerId, request.TargetFolderId.Value, cancellationToken);
        }

        var targetName = string.IsNullOrWhiteSpace(request.NewName)
            ? BuildCopyName(source.OriginalName, source.Extension)
            : _validationService.ValidateMetadata(request.NewName, declaredSizeBytes: null).SafeOriginalName;

        var quotaPreview = await GetOrCreateQuotaAsync(ownerId, cancellationToken);
        quotaPreview.EnsureCanReserve(source.SizeBytes);

        var now = _dateTimeProvider.UtcNow;
        var newStoredName = _validationService.GenerateStoredFileName();
        var newStorageKey = StorageKey.CreateForUser(ownerId, now, newStoredName);

        await _fileStorage.CopyAsync(source.StorageKey, newStorageKey, cancellationToken);

        try
        {
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            FileItem? copy = null;

            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

                var quota = await _dbContext.UserStorageQuotas
                    .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken)
                    ?? throw new InvalidOperationException("User storage quota record is missing.");

                quota.Reserve(source.SizeBytes, now);

                copy = source.CreateCopy(
                    targetName,
                    newStoredName,
                    newStorageKey,
                    request.TargetFolderId,
                    ownerId,
                    now);

                _dbContext.Files.Add(copy);
                _dbContext.FileActivities.Add(FileActivity.Create(
                    ownerId,
                    FileActivityType.Copied,
                    TargetEntityType.File,
                    copy.Id,
                    copy.OriginalName,
                    now,
                    details: $"Copied from '{source.OriginalName}'",
                    ipAddress: _currentUserService.IpAddress));

                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });

            return ToDto(copy!);
        }
        catch (DbUpdateConcurrencyException)
        {
            await TryCleanupBlobAsync(newStorageKey);
            throw new ConflictAppException(
                "Storage quota was updated concurrently. Please retry copying the file.",
                "concurrency_conflict");
        }
        catch
        {
            await TryCleanupBlobAsync(newStorageKey);
            throw;
        }
    }

    public async Task<FileItemDto> SetStarredAsync(
        Guid ownerId,
        Guid fileId,
        SetStarredRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var file = await GetOwnedFileForUpdateAsync(ownerId, fileId, cancellationToken);
        var now = _dateTimeProvider.UtcNow;
        file.SetStarred(request.IsStarred, now);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            request.IsStarred ? FileActivityType.Starred : FileActivityType.Unstarred,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(file);
    }

    public async Task SoftDeleteAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var file = await GetOwnedFileForUpdateAsync(ownerId, fileId, cancellationToken);
        var now = _dateTimeProvider.UtcNow;

        file.SoftDelete(ownerId, Guid.NewGuid(), now);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.SoftDeleted,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
        LogFileSoftDeleted(_logger, file.Id, ownerId);
    }

    private async Task<FileItem> GetOwnedFileForUpdateAsync(
        Guid ownerId,
        Guid fileId,
        CancellationToken cancellationToken) =>
        await _dbContext.Files
            .FirstOrDefaultAsync(f => f.Id == fileId && f.OwnerId == ownerId, cancellationToken)
        ?? throw new NotFoundAppException("File not found.", "file_not_found");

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
            throw new NotFoundAppException("Target folder not found.", "folder_not_found");
        }
    }

    private async Task<UserStorageQuota> GetOrCreateQuotaAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var quota = await _dbContext.UserStorageQuotas
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.UserId == ownerId, cancellationToken);

        return quota ?? UserStorageQuota.CreateDefault(ownerId, _dateTimeProvider.UtcNow);
    }

    private async Task TryCleanupBlobAsync(StorageKey storageKey)
    {
        try
        {
            await _fileStorage.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogBlobCleanupFailed(_logger, ex, storageKey.Value);
        }
    }

    private static string BuildCopyName(string originalName, string extension)
    {
        var nameWithoutExt = string.IsNullOrEmpty(extension)
            ? originalName
            : originalName[..^extension.Length];

        var candidate = $"{nameWithoutExt} - copy{extension}";
        return candidate.Length <= 255 ? candidate : $"copy-{Guid.NewGuid():N}{extension}";
    }

    internal static FileItemDto ToDto(FileItem f) =>
        new(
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
            f.UpdatedAtUtc);

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Uploaded file {FileId} for user {OwnerId} ({SizeBytes} bytes).")]
    private static partial void LogFileUploaded(ILogger logger, Guid fileId, Guid ownerId, long sizeBytes);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Information, Message = "Soft-deleted file {FileId} for user {OwnerId}.")]
    private static partial void LogFileSoftDeleted(ILogger logger, Guid fileId, Guid ownerId);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Error, Message = "Failed to clean up orphaned storage blob '{StorageKey}'.")]
    private static partial void LogBlobCleanupFailed(ILogger logger, Exception exception, string storageKey);
}
