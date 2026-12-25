using CloudVault.Domain.Entities;
using CloudVault.Domain.Exceptions;

namespace CloudVault.Tests.Domain;

public sealed class FolderTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_Should_Set_Expected_Initial_State()
    {
        var ownerId = Guid.NewGuid();
        var folder = Folder.Create("Documents", ownerId, null, Now);

        Assert.NotEqual(Guid.Empty, folder.Id);
        Assert.Equal("Documents", folder.Name);
        Assert.Equal("DOCUMENTS", folder.NormalizedName);
        Assert.Equal(ownerId, folder.OwnerId);
        Assert.Null(folder.ParentFolderId);
        Assert.False(folder.IsDeleted);
        Assert.False(folder.IsStarred);
        Assert.Equal(Now, folder.CreatedAtUtc);
    }

    [Fact]
    public void MoveTo_Should_Prevent_Moving_Into_Itself()
    {
        var folder = Folder.Create("Root", Guid.NewGuid(), null, Now);

        Assert.Throws<CircularFolderHierarchyException>(() =>
            folder.MoveTo(folder.Id, new HashSet<Guid>(), Now.AddMinutes(1)));
    }

    [Fact]
    public void MoveTo_Should_Prevent_Circular_Hierarchy()
    {
        var ownerId = Guid.NewGuid();
        var parent = Folder.Create("Parent", ownerId, null, Now);
        var child = Folder.Create("Child", ownerId, parent.Id, Now);
        var targetAncestors = new HashSet<Guid> { parent.Id };

        Assert.Throws<CircularFolderHierarchyException>(() =>
            parent.MoveTo(child.Id, targetAncestors, Now.AddMinutes(1)));
    }

    [Fact]
    public void MoveTo_Should_Allow_Moving_To_Unrelated_Folder_Or_Root()
    {
        var ownerId = Guid.NewGuid();
        var folderA = Folder.Create("A", ownerId, null, Now);
        var folderB = Folder.Create("B", ownerId, null, Now);

        folderA.MoveTo(folderB.Id, new HashSet<Guid>(), Now.AddMinutes(5));
        Assert.Equal(folderB.Id, folderA.ParentFolderId);

        folderA.MoveTo(null, new HashSet<Guid>(), Now.AddMinutes(10));
        Assert.Null(folderA.ParentFolderId);
    }

    [Fact]
    public void SoftDelete_And_Restore_Should_Manage_Batch_And_Prevent_Mutations_While_Deleted()
    {
        var ownerId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var folder = Folder.Create("Projects", ownerId, null, Now);

        folder.SoftDelete(ownerId, batchId, Now.AddMinutes(1));
        Assert.True(folder.IsDeleted);
        Assert.Equal(batchId, folder.DeletedBatchId);
        Assert.Throws<ValidationDomainException>(() => folder.Rename("New", Now.AddMinutes(2)));

        folder.Restore(Now.AddMinutes(3));
        Assert.False(folder.IsDeleted);
        Assert.Null(folder.DeletedAtUtc);
        Assert.Null(folder.DeletedById);
        Assert.Null(folder.DeletedBatchId);

        folder.Rename("Renamed", Now.AddMinutes(4));
        Assert.Equal("Renamed", folder.Name);
    }
}
