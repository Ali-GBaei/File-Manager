using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;

namespace CloudVault.Tests.Domain;

public sealed class FileItemTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("photo.png", "image/png", FileCategory.Image)]
    [InlineData("movie.mp4", "video/mp4", FileCategory.Video)]
    [InlineData("track.mp3", "audio/mpeg", FileCategory.Audio)]
    [InlineData("spec.pdf", "application/pdf", FileCategory.Pdf)]
    [InlineData("notes.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FileCategory.Document)]
    [InlineData("backup.zip", "application/zip", FileCategory.Archive)]
    [InlineData("data.bin", "application/octet-stream", FileCategory.Other)]
    public void Create_Should_Classify_Category_Accurately(string name, string contentType, FileCategory expected)
    {
        var ownerId = Guid.NewGuid();
        var key = StorageKey.CreateForUser(ownerId, Now, "abc.dat");
        var file = FileItem.Create(name, "abc.dat", contentType, 1024, StorageProviderType.Local, key, "sha256hex", null, ownerId, Now);

        Assert.Equal(expected, file.Category);
    }

    [Fact]
    public void CreateCopy_Should_Create_Independent_FileItem_With_New_StorageKey()
    {
        var ownerId = Guid.NewGuid();
        var targetFolderId = Guid.NewGuid();
        var originalKey = StorageKey.CreateForUser(ownerId, Now, "orig.bin");
        var copyKey = StorageKey.CreateForUser(ownerId, Now, "copy.bin");

        var original = FileItem.Create("budget.xlsx", "orig.bin", "application/octet-stream", 2048, StorageProviderType.Local, originalKey, "abc123", null, ownerId, Now);
        var copy = original.CreateCopy("budget - copy.xlsx", "copy.bin", copyKey, targetFolderId, ownerId, Now.AddMinutes(2));

        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal("budget - copy.xlsx", copy.OriginalName);
        Assert.Equal("copy.bin", copy.StoredName);
        Assert.Equal(copyKey, copy.StorageKey);
        Assert.Equal(original.Checksum, copy.Checksum);
        Assert.Equal(original.SizeBytes, copy.SizeBytes);
        Assert.Equal(targetFolderId, copy.FolderId);
    }

    [Fact]
    public void Create_Should_Reject_Negative_Size()
    {
        var ownerId = Guid.NewGuid();
        var key = StorageKey.CreateForUser(ownerId, Now, "abc.dat");

        Assert.Throws<ValidationDomainException>(() =>
            FileItem.Create("a.txt", "abc.dat", "text/plain", -1, StorageProviderType.Local, key, "hash", null, ownerId, Now));
    }

    [Fact]
    public void Rename_Should_Update_Extension_And_Category()
    {
        var ownerId = Guid.NewGuid();
        var key = StorageKey.CreateForUser(ownerId, Now, "abc.dat");
        var file = FileItem.Create("doc.txt", "abc.dat", "application/octet-stream", 10, StorageProviderType.Local, key, "hash", null, ownerId, Now);

        file.Rename("doc.pdf", Now.AddMinutes(1));

        Assert.Equal(".pdf", file.Extension);
        Assert.Equal(FileCategory.Pdf, file.Category);
    }
}
