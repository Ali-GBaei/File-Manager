using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;

namespace CloudVault.Tests.Domain;

public sealed class StorageKeyTests
{
    [Theory]
    [InlineData("user1/2026/12/file.bin", "user1/2026/12/file.bin")]
    [InlineData("user1\\2026\\12\\file.bin", "user1/2026/12/file.bin")]
    [InlineData("  folder/sub/abc.dat  ", "folder/sub/abc.dat")]
    public void FromRelativePath_Should_Normalize_Valid_Keys(string input, string expected)
    {
        var key = StorageKey.FromRelativePath(input);
        Assert.Equal(expected, key.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/etc/passwd")]
    [InlineData("\\server\\share\\file")]
    [InlineData("C:\\Windows\\System32\\cmd.exe")]
    [InlineData("D:/CloudVaultStorage/file.bin")]
    [InlineData("../secret.txt")]
    [InlineData("user1/../../secret.txt")]
    [InlineData("user1/./file.txt")]
    [InlineData("user1//file.txt")]
    [InlineData("user1/file.txt/")]
    [InlineData("user1/file\0.txt")]
    public void FromRelativePath_Should_Reject_Unsafe_Or_Invalid_Keys(string input)
    {
        Assert.Throws<ValidationDomainException>(() => StorageKey.FromRelativePath(input));
    }

    [Fact]
    public void CreateForUser_Should_Build_Relative_Partitioned_Key()
    {
        var ownerId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var utc = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

        var key = StorageKey.CreateForUser(ownerId, utc, "9a8b7c.bin");

        Assert.Equal("11111111222233334444555555555555/2026/12/9a8b7c.bin", key.Value);
    }

    [Theory]
    [InlineData("../evil.bin")]
    [InlineData("sub/evil.bin")]
    [InlineData("..")]
    public void CreateForUser_Should_Reject_NonSingle_StoredName(string storedName)
    {
        Assert.Throws<ValidationDomainException>(() =>
            StorageKey.CreateForUser(Guid.NewGuid(), DateTime.UtcNow, storedName));
    }
}
