using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CloudVault.Infrastructure.Identity;

internal sealed record GeneratedAccessToken(string Token, string JwtId, DateTime ExpiresAtUtc);

internal sealed record GeneratedRefreshToken(string RawToken, string TokenHash, DateTime ExpiresAtUtc);

internal sealed class JwtTokenService
{
    private readonly JwtOptions _options;
    private readonly JsonWebTokenHandler _tokenHandler = new();

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public GeneratedAccessToken GenerateAccessToken(
        ApplicationUser user,
        IReadOnlyCollection<string> roles,
        DateTime utcNow)
    {
        var jti = Guid.NewGuid().ToString("N");
        var expiresAtUtc = utcNow.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, jti),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email ?? string.Empty)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var keyBytes = Encoding.UTF8.GetBytes(_options.SecretKey);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = utcNow,
            NotBefore = utcNow,
            Expires = expiresAtUtc,
            SigningCredentials = credentials
        };

        var token = _tokenHandler.CreateToken(descriptor);
        return new GeneratedAccessToken(token, jti, expiresAtUtc);
    }

    public GeneratedRefreshToken GenerateRefreshToken(DateTime utcNow)
    {
        var rawBytes = RandomNumberGenerator.GetBytes(64);
        var rawToken = WebEncoders.Base64UrlEncode(rawBytes);
        var tokenHash = HashToken(rawToken);
        var expiresAtUtc = utcNow.AddDays(_options.RefreshTokenDays);

        return new GeneratedRefreshToken(rawToken, tokenHash, expiresAtUtc);
    }

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(bytes);
    }
}
