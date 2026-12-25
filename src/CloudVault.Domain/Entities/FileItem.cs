using CloudVault.Domain.Common;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;

namespace CloudVault.Domain.Entities;

public sealed class FileItem : AuditableEntity, ISoftDeletable
{
    private readonly List<FileShare> _shares = [];

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg", ".ico", ".tiff", ".avif" };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".webm", ".mkv", ".mov", ".avi", ".wmv", ".m4v" };

    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".ogg", ".flac", ".aac", ".m4a", ".opus", ".wma" };

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp", ".txt", ".md", ".csv", ".rtf", ".json", ".xml" };

    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz" };

    public string OriginalName { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string StoredName { get; private set; } = string.Empty;
    public string Extension { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public FileCategory Category { get; private set; }
    public long SizeBytes { get; private set; }
    public StorageProviderType StorageProvider { get; private set; }
    public StorageKey StorageKey { get; private set; } = null!;
    public string Checksum { get; private set; } = string.Empty;
    public Guid? FolderId { get; private set; }
    public Guid OwnerId { get; private set; }
    public bool IsStarred { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }
    public Guid? DeletedById { get; private set; }
    public Guid? DeletedBatchId { get; private set; }

    public Folder? Folder { get; private set; }
    public IReadOnlyCollection<FileShare> Shares => _shares.AsReadOnly();

    private FileItem()
    {
    }

    private FileItem(
        Guid id,
        FileName originalName,
        string storedName,
        string extension,
        string contentType,
        FileCategory category,
        long sizeBytes,
        StorageProviderType storageProvider,
        StorageKey storageKey,
        string checksum,
        Guid? folderId,
        Guid ownerId,
        DateTime utcNow)
        : base(id, utcNow)
    {
        OriginalName = originalName.Value;
        NormalizedName = originalName.NormalizedValue;
        StoredName = storedName;
        Extension = extension;
        ContentType = contentType;
        Category = category;
        SizeBytes = sizeBytes;
        StorageProvider = storageProvider;
        StorageKey = storageKey;
        Checksum = checksum;
        FolderId = folderId;
        OwnerId = ownerId;
    }

    public static FileItem Create(
        string originalName,
        string storedName,
        string contentType,
        long sizeBytes,
        StorageProviderType storageProvider,
        StorageKey storageKey,
        string checksum,
        Guid? folderId,
        Guid ownerId,
        DateTime utcNow)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ValidationDomainException("File owner ID cannot be empty.", "invalid_owner_id");
        }

        if (folderId == Guid.Empty)
        {
            throw new ValidationDomainException("Folder ID cannot be an empty GUID.", "invalid_folder_id");
        }

        if (string.IsNullOrWhiteSpace(storedName) || storedName.Length > DomainConstants.MaxStoredNameLength)
        {
            throw new ValidationDomainException("Stored file name is invalid.", "invalid_stored_name");
        }

        if (string.IsNullOrWhiteSpace(contentType) || contentType.Length > DomainConstants.MaxContentTypeLength)
        {
            throw new ValidationDomainException("Content type is invalid.", "invalid_content_type");
        }

        if (sizeBytes < 0)
        {
            throw new ValidationDomainException("File size cannot be negative.", "invalid_file_size");
        }

        if (string.IsNullOrWhiteSpace(checksum) || checksum.Length > DomainConstants.MaxChecksumLength)
        {
            throw new ValidationDomainException("Checksum is required and must be valid.", "invalid_checksum");
        }

        ArgumentNullException.ThrowIfNull(storageKey);

        var validatedName = FileName.Create(originalName, DomainConstants.MaxFileNameLength);
        var extension = validatedName.GetExtension();
        if (extension.Length > DomainConstants.MaxExtensionLength)
        {
            throw new ValidationDomainException(
                $"File extension cannot exceed {DomainConstants.MaxExtensionLength} characters.",
                "invalid_extension");
        }

        var category = ClassifyCategory(extension, contentType);

        return new FileItem(
            Guid.NewGuid(),
            validatedName,
            storedName.Trim(),
            extension,
            contentType.Trim().ToLowerInvariant(),
            category,
            sizeBytes,
            storageProvider,
            storageKey,
            checksum.Trim().ToLowerInvariant(),
            folderId,
            ownerId,
            utcNow);
    }

    public void Rename(string newName, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot rename a deleted file.");
        var validatedName = FileName.Create(newName, DomainConstants.MaxFileNameLength);
        var newExtension = validatedName.GetExtension();
        if (newExtension.Length > DomainConstants.MaxExtensionLength)
        {
            throw new ValidationDomainException(
                $"File extension cannot exceed {DomainConstants.MaxExtensionLength} characters.",
                "invalid_extension");
        }

        OriginalName = validatedName.Value;
        NormalizedName = validatedName.NormalizedValue;
        Extension = newExtension;
        Category = ClassifyCategory(newExtension, ContentType);
        MarkUpdated(utcNow);
    }

    public void MoveTo(Guid? targetFolderId, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot move a deleted file.");

        if (targetFolderId == Guid.Empty)
        {
            throw new ValidationDomainException("Target folder ID cannot be an empty GUID.", "invalid_folder_id");
        }

        FolderId = targetFolderId;
        MarkUpdated(utcNow);
    }

    public FileItem CreateCopy(
        string newOriginalName,
        string newStoredName,
        StorageKey newStorageKey,
        Guid? targetFolderId,
        Guid targetOwnerId,
        DateTime utcNow)
    {
        EnsureNotDeleted("Cannot copy a deleted file.");

        return Create(
            newOriginalName,
            newStoredName,
            ContentType,
            SizeBytes,
            StorageProvider,
            newStorageKey,
            Checksum,
            targetFolderId,
            targetOwnerId,
            utcNow);
    }

    public void SetStarred(bool isStarred, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot change starred state of a deleted file.");
        IsStarred = isStarred;
        MarkUpdated(utcNow);
    }

    public void SoftDelete(Guid deletedById, Guid batchId, DateTime utcNow)
    {
        if (deletedById == Guid.Empty)
        {
            throw new ValidationDomainException("DeletedById cannot be empty.", "invalid_user_id");
        }

        if (batchId == Guid.Empty)
        {
            throw new ValidationDomainException("Delete batch ID cannot be empty.", "invalid_batch_id");
        }

        if (IsDeleted)
        {
            return;
        }

        var normalizedUtc = EnsureUtc(utcNow);
        IsDeleted = true;
        DeletedAtUtc = normalizedUtc;
        DeletedById = deletedById;
        DeletedBatchId = batchId;
        MarkUpdated(normalizedUtc);
    }

    public void Restore(DateTime utcNow, Guid? newFolderId = null, bool overrideFolder = false)
    {
        if (!IsDeleted)
        {
            return;
        }

        if (overrideFolder)
        {
            FolderId = newFolderId;
        }

        IsDeleted = false;
        DeletedAtUtc = null;
        DeletedById = null;
        DeletedBatchId = null;
        MarkUpdated(utcNow);
    }

    public static FileCategory ClassifyCategory(string extension, string? contentType = null)
    {
        if (string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return FileCategory.Pdf;
        }

        if (ImageExtensions.Contains(extension) ||
            (contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return FileCategory.Image;
        }

        if (VideoExtensions.Contains(extension) ||
            (contentType?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return FileCategory.Video;
        }

        if (AudioExtensions.Contains(extension) ||
            (contentType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return FileCategory.Audio;
        }

        if (ArchiveExtensions.Contains(extension))
        {
            return FileCategory.Archive;
        }

        if (DocumentExtensions.Contains(extension) ||
            (contentType?.StartsWith("text/", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return FileCategory.Document;
        }

        return FileCategory.Other;
    }

    private void EnsureNotDeleted(string message)
    {
        if (IsDeleted)
        {
            throw new ValidationDomainException(message, "file_deleted");
        }
    }
}
