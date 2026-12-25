using CloudVault.Application.Auth.DTOs;
using CloudVault.Application.Auth.Validators;

namespace CloudVault.Tests.Auth;

public sealed class AuthValidatorsTests
{
    private readonly RegisterRequestValidator _registerValidator = new();
    private readonly ChangePasswordRequestValidator _changePasswordValidator = new();

    [Fact]
    public void RegisterValidator_Should_Accept_Valid_Request()
    {
        var request = new RegisterRequest("user@example.com", "StrongP@ss1", "StrongP@ss1", "Alex Morgan");
        var result = _registerValidator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("not-an-email", "StrongP@ss1", "StrongP@ss1", "Alex")]
    [InlineData("a@b.com", "short1!", "short1!", "Alex")]
    [InlineData("a@b.com", "lowercase1!", "lowercase1!", "Alex")]
    [InlineData("a@b.com", "UPPERCASE1!", "UPPERCASE1!", "Alex")]
    [InlineData("a@b.com", "NoDigitsHere!", "NoDigitsHere!", "Alex")]
    [InlineData("a@b.com", "NoSpecial123", "NoSpecial123", "Alex")]
    [InlineData("a@b.com", "StrongP@ss1", "Mismatch@1", "Alex")]
    [InlineData("a@b.com", "StrongP@ss1", "StrongP@ss1", "A")]
    public void RegisterValidator_Should_Reject_Invalid_Requests(
        string email,
        string password,
        string confirmPassword,
        string displayName)
    {
        var request = new RegisterRequest(email, password, confirmPassword, displayName);
        var result = _registerValidator.Validate(request);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void ChangePasswordValidator_Should_Reject_Same_Password()
    {
        var request = new ChangePasswordRequest("SameP@ss1", "SameP@ss1", "SameP@ss1");
        var result = _changePasswordValidator.Validate(request);

        Assert.False(result.IsValid);
    }
}
