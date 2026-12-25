using CloudVault.Application.Auth;
using CloudVault.Application.Auth.DTOs;
using CloudVault.Application.Auth.Interfaces;
using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CloudVault.Infrastructure.Identity;

internal sealed partial class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly CloudVaultDbContext _dbContext;
    private readonly JwtTokenService _jwtTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        CloudVaultDbContext dbContext,
        JwtTokenService jwtTokenService,
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService currentUserService,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            throw new ConflictAppException("An account with this email already exists.", "email_already_exists");
        }

        var now = _dateTimeProvider.UtcNow;
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        AuthResponse? response = null;

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            var createResult = await _userManager.CreateAsync(user, request.Password);
            if (!createResult.Succeeded)
            {
                throw ToValidationException(createResult);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, Roles.User);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to assign default role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
            }

            var quota = UserStorageQuota.CreateDefault(user.Id, now);
            _dbContext.UserStorageQuotas.Add(quota);

            var roles = new[] { Roles.User };
            response = await IssueTokensAsync(user, roles, now, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        });

        LogUserRegistered(_logger, user.Id);
        return response!;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            throw new UnauthorizedAppException("Invalid email or password.", "invalid_credentials");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            LogLockedOutAttempt(_logger, user.Id);
            throw new UnauthorizedAppException(
                "Account is temporarily locked due to multiple failed login attempts. Please try again later.",
                "account_locked");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedAppException("Invalid email or password.", "invalid_credentials");
        }

        if (user.AccessFailedCount > 0)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        var now = _dateTimeProvider.UtcNow;

        var response = await IssueTokensAsync(user, roles, now, cancellationToken);
        LogUserLoggedIn(_logger, user.Id);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var tokenHash = JwtTokenService.HashToken(request.RefreshToken);
        var now = _dateTimeProvider.UtcNow;

        var existingToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedAppException("Invalid refresh token.", "invalid_refresh_token");
        }

        // Reuse detection: if a revoked token is presented again, revoke all active tokens for this user.
        if (existingToken.IsRevoked)
        {
            LogRefreshTokenReuseDetected(_logger, existingToken.UserId);
            await RevokeAllActiveTokensAsync(
                existingToken.UserId,
                now,
                "Refresh token reuse detected.",
                cancellationToken);
            throw new UnauthorizedAppException("Refresh token is no longer valid.", "refresh_token_reused");
        }

        if (existingToken.IsExpired(now))
        {
            existingToken.Revoke(now, "Expired", _currentUserService.IpAddress);
            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAppException("Refresh token has expired.", "refresh_token_expired");
        }

        var user = await _userManager.FindByIdAsync(existingToken.UserId.ToString());
        if (user is null)
        {
            existingToken.Revoke(now, "User not found", _currentUserService.IpAddress);
            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAppException("Invalid refresh token.", "invalid_refresh_token");
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles, now);
        var newRefreshToken = _jwtTokenService.GenerateRefreshToken(now);

        existingToken.Revoke(now, "Rotated", _currentUserService.IpAddress, newRefreshToken.TokenHash);

        var replacementEntity = RefreshToken.Create(
            user.Id,
            newRefreshToken.TokenHash,
            now,
            newRefreshToken.ExpiresAtUtc,
            accessToken.JwtId,
            _currentUserService.IpAddress,
            _currentUserService.UserAgent);

        _dbContext.RefreshTokens.Add(replacementEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            newRefreshToken.RawToken,
            newRefreshToken.ExpiresAtUtc,
            ToProfileDto(user, roles));
    }

    public async Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            await RevokeAllActiveTokensAsync(userId, now, "User logged out.", cancellationToken);
            return;
        }

        var tokenHash = JwtTokenService.HashToken(request.RefreshToken);
        var token = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.UserId == userId, cancellationToken);

        if (token is not null && !token.IsRevoked)
        {
            token.Revoke(now, "User logged out.", _currentUserService.IpAddress);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundAppException("User not found.", "user_not_found");

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        return ToProfileDto(user, roles);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundAppException("User not found.", "user_not_found");

        user.DisplayName = request.DisplayName.Trim();
        user.UpdatedAtUtc = _dateTimeProvider.UtcNow;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw ToValidationException(result);
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        return ToProfileDto(user, roles);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundAppException("User not found.", "user_not_found");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            throw ToValidationException(result);
        }

        var now = _dateTimeProvider.UtcNow;
        user.UpdatedAtUtc = now;
        await _userManager.UpdateAsync(user);

        // Revoke all refresh tokens so other sessions must re-authenticate after a password change.
        await RevokeAllActiveTokensAsync(userId, now, "Password changed.", cancellationToken);
        LogPasswordChanged(_logger, userId);
    }

    private async Task<AuthResponse> IssueTokensAsync(
        ApplicationUser user,
        IReadOnlyCollection<string> roles,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles, now);
        var refreshToken = _jwtTokenService.GenerateRefreshToken(now);

        var refreshTokenEntity = RefreshToken.Create(
            user.Id,
            refreshToken.TokenHash,
            now,
            refreshToken.ExpiresAtUtc,
            accessToken.JwtId,
            _currentUserService.IpAddress,
            _currentUserService.UserAgent);

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshToken.RawToken,
            refreshToken.ExpiresAtUtc,
            ToProfileDto(user, roles));
    }

    private async Task RevokeAllActiveTokensAsync(
        Guid userId,
        DateTime now,
        string reason,
        CancellationToken cancellationToken)
    {
        var activeTokens = await _dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        if (activeTokens.Count == 0)
        {
            return;
        }

        foreach (var token in activeTokens)
        {
            token.Revoke(now, reason, _currentUserService.IpAddress);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static UserProfileDto ToProfileDto(ApplicationUser user, IReadOnlyCollection<string> roles) =>
        new(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            user.AvatarUrl,
            roles.ToArray(),
            user.CreatedAtUtc);

    private static ValidationAppException ToValidationException(IdentityResult result)
    {
        var errors = result.Errors
            .GroupBy(e => e.Code.Contains("Password", StringComparison.OrdinalIgnoreCase) ? "password" : "identity")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        return new ValidationAppException(errors);
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Information, Message = "Registered new user {UserId}.")]
    private static partial void LogUserRegistered(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2102, Level = LogLevel.Information, Message = "User {UserId} authenticated successfully.")]
    private static partial void LogUserLoggedIn(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2103, Level = LogLevel.Warning, Message = "Login attempt for locked-out user {UserId}.")]
    private static partial void LogLockedOutAttempt(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2104, Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}. All active refresh tokens revoked.")]
    private static partial void LogRefreshTokenReuseDetected(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2105, Level = LogLevel.Information, Message = "Password changed for user {UserId}. All active refresh tokens revoked.")]
    private static partial void LogPasswordChanged(ILogger logger, Guid userId);
}
