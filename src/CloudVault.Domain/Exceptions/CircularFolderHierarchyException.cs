namespace CloudVault.Domain.Exceptions;

public sealed class CircularFolderHierarchyException : DomainException
{
    public Guid FolderId { get; }
    public Guid TargetParentFolderId { get; }

    public CircularFolderHierarchyException(Guid folderId, Guid targetParentFolderId)
        : base(
            "circular_folder_hierarchy",
            $"Cannot move folder '{folderId}' into folder '{targetParentFolderId}' because it would create a circular hierarchy.")
    {
        FolderId = folderId;
        TargetParentFolderId = targetParentFolderId;
    }
}
