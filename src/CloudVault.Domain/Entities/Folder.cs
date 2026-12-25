using CloudVault.Domain.Common;
using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;

namespace CloudVault.Domain.Entities;

public sealed class Folder : AuditableEntity, ISoftDeletable
{
    private readonly List<Folder> _subFolders = [];
    private readonly List<FileItem> _files = [];

    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public Guid? ParentFolderId { get; private set; }
    public Guid OwnerId { get; private set; }
    public bool IsStarred { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }
    public Guid? DeletedById { get; private set; }
    public Guid? DeletedBatchId { get; private set; }

    public Folder? ParentFolder { get; private set; }
    public IReadOnlyCollection<Folder> SubFolders => _subFolders.AsReadOnly();
    public IReadOnlyCollection<FileItem> Files => _files.AsReadOnly();

    private Folder()
    {
    }

    private Folder(
        Guid id,
        FileName name,
        Guid ownerId,
        Guid? parentFolderId,
        DateTime utcNow)
        : base(id, utcNow)
    {
        Name = name.Value;
        NormalizedName = name.NormalizedValue;
        OwnerId = ownerId;
        ParentFolderId = parentFolderId;
    }

    public static Folder Create(
        string name,
        Guid ownerId,
        Guid? parentFolderId,
        DateTime utcNow)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ValidationDomainException("Folder owner ID cannot be empty.", "invalid_owner_id");
        }

        if (parentFolderId == Guid.Empty)
        {
            throw new ValidationDomainException("Parent folder ID cannot be an empty GUID.", "invalid_parent_folder");
        }

        var validatedName = FileName.Create(name, DomainConstants.MaxFolderNameLength);
        return new Folder(Guid.NewGuid(), validatedName, ownerId, parentFolderId, utcNow);
    }

    public void Rename(string newName, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot rename a deleted folder.");
        var validatedName = FileName.Create(newName, DomainConstants.MaxFolderNameLength);
        Name = validatedName.Value;
        NormalizedName = validatedName.NormalizedValue;
        MarkUpdated(utcNow);
    }

    /// <summary>
    /// Moves the folder under a new parent folder.
    /// <paramref name="targetAncestorIds"/> must contain the ancestor IDs of <paramref name="newParentFolderId"/>
    /// (walking upward to root) so circular hierarchies can be prevented purely within the domain.
    /// </summary>
    public void MoveTo(Guid? newParentFolderId, IReadOnlySet<Guid> targetAncestorIds, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot move a deleted folder.");
        ArgumentNullException.ThrowIfNull(targetAncestorIds);

        if (newParentFolderId == Guid.Empty)
        {
            throw new ValidationDomainException("Target parent folder ID cannot be an empty GUID.", "invalid_parent_folder");
        }

        if (newParentFolderId.HasValue)
        {
            if (newParentFolderId.Value == Id || targetAncestorIds.Contains(Id))
            {
                throw new CircularFolderHierarchyException(Id, newParentFolderId.Value);
            }
        }

        ParentFolderId = newParentFolderId;
        MarkUpdated(utcNow);
    }

    public void SetStarred(bool isStarred, DateTime utcNow)
    {
        EnsureNotDeleted("Cannot change starred state of a deleted folder.");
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

    public void Restore(DateTime utcNow, Guid? newParentFolderId = null, bool overrideParent = false)
    {
        if (!IsDeleted)
        {
            return;
        }

        if (overrideParent)
        {
            ParentFolderId = newParentFolderId;
        }

        IsDeleted = false;
        DeletedAtUtc = null;
        DeletedById = null;
        DeletedBatchId = null;
        MarkUpdated(utcNow);
    }

    private void EnsureNotDeleted(string message)
    {
        if (IsDeleted)
        {
            throw new ValidationDomainException(message, "folder_deleted");
        }
    }
}
