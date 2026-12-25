using CloudVault.Domain.Exceptions;
using CloudVault.Domain.ValueObjects;

namespace CloudVault.Tests.Domain;

public sealed class FileNameTests
{
    [Theory]
    [InlineData("report.pdf", "report.pdf", ".pdf")]
    [InlineData("  Quarterly Report.DOCX  ", "Quarterly Report.DOCX", ".docx")]
    [InlineData("README", "README", "")]
    [InlineData(".gitignore", ".gitignore", "")]
    public void Create_Should_Trim_And_Extract_Extension(string input, string expected, string expectedExt)
    {
        var fileName = FileName.Create(input);

        Assert.Equal(expected, fileName.Value);
        Assert.Equal(expected.ToUpperInvariant(), fileName.NormalizedValue);
        Assert.Equal(expectedExt, fileName.GetExtension());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("trailing.")]
    [InlineData("dir/file.txt")]
    [InlineData("dir\\file.txt")]
    [InlineData("bad:name.txt")]
    [InlineData("bad*name.txt")]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData("COM1.log")]
    public void Create_Should_Reject_Invalid_Or_Reserved_Names(string input)
    {
        Assert.Throws<ValidationDomainException>(() => FileName.Create(input));
    }

    [Fact]
    public void Create_Should_Reject_Name_Exceeding_MaxLength()
    {
        var tooLong = new string('a', 256);
        Assert.Throws<ValidationDomainException>(() => FileName.Create(tooLong));
    }
}
