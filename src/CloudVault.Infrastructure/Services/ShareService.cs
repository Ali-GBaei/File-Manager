using System.Security.Cryptography;
using System.Text;
using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Shares.DTOs;
using CloudVault.Application.Shares.Interfaces;
using CloudVault.Application.Storage;
using CloudVault.Domain.Entities;
using CloudVault.Domain.Enums;
using CloudVault.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using DomainFileShare = CloudVault.Domain.Entities.FileShare;

namespace CloudVault.Infrastructure.Services;

internal sealed class ShareService : IShareService
{
    private static readonly object PasswordHasherUser = new();

    private readonly CloudVaultDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly PasswordHasher<object> _passwordHasher = new();

    public ShareService(
        CloudVaultDbContext dbContext,
        IFileStorage fileStorage,
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
    }

    public async Task<CreateShareResponse> CreateAsync(
        Guid ownerId,
        CreateShareRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var file = await _dbContext.Files
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == request.FileItemId && f.OwnerId == ownerId, cancellationToken)
            ?? throw new NotFoundAppException("File not found.", "file_not_found");

        var now = _dateTimeProvider.UtcNow;
        var rawToken = GenerateShareToken();
        var tokenHash = HashToken(rawToken);
        var tokenPrefix = rawToken[..Math.Min(12, rawToken.Length)];

        string? passwordHash = null;
        if (!string.IsNullOrEmpty(request.Password))
        {
            passwordHash = _passwordHasher.HashPassword(PasswordHasherUser, request.Password);
        }

        var share = DomainFileShare.Create(
            file.Id,
            ownerId,
            tokenHash,
            tokenPrefix,
            request.Permission,
            passwordHash,
            request.ExpiresAtUtc,
            request.MaxAccessCount,
            now);

        _dbContext.FileShares.Add(share);
        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.Shared,
            TargetEntityType.File,
            file.Id,
            file.OriginalName,
            now,
            details: $"Permission: {request.Permission}",
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new CreateShareResponse(ToDto(share, file.OriginalName, now), rawToken);
    }

    public async Task<IReadOnlyList<ShareDto>> ListAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;

        var rows = await _dbContext.FileShares
            .AsNoTracking()
            .Include(s => s.FileItem)
            .Where(s => s.OwnerId == ownerId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return rows
            .Select(s => ToDto(s, s.FileItem.OriginalName, now))
            .ToList();
    }

    public async Task RevokeAsync(Guid ownerId, Guid shareId, CancellationToken cancellationToken = default)
    {
        var share = await _dbContext.FileShares
            .Include(s => s.FileItem)
            .FirstOrDefaultAsync(s => s.Id == shareId && s.OwnerId == ownerId, cancellationToken)
            ?? throw new NotFoundAppException("Share link not found.", "share_not_found");

        var now = _dateTimeProvider.UtcNow;
        share.Revoke(now);

        _dbContext.FileActivities.Add(FileActivity.Create(
            ownerId,
            FileActivityType.ShareRevoked,
            TargetEntityType.File,
            share.FileItemId,
            share.FileItem.OriginalName,
            now,
            ipAddress: _currentUserService.IpAddress));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PublicShareInfoDto> GetPublicInfoAsync(string token, CancellationToken cancellationToken = default)
    {
        var share = await FindShareByTokenAsync(token, tracking: false, cancellationToken);
        var now = _dateTimeProvider.UtcNow;

        share.EnsureAccessible(now);

        return new PublicShareInfoDto(
            share.FileItem.OriginalName,
            share.FileItem.Extension,
            share.FileItem.ContentType,
            share.FileItem.Category,
            share.FileItem.SizeBytes,
            share.Permission,
            share.RequiresPassword,
            share.ExpiresAtUtc);
    }

    public async Task<FileDownloadResult> AccessPublicFileAsync(
        string token,
        PublicShareAccessRequest? request,
        bool isDownload,
        CancellationToken cancellationToken = default)
    {
        var share = await FindShareByTokenAsync(token, tracking: true, cancellationToken);
        var now = _dateTimeProvider.UtcNow;

        share.EnsureAccessible(now);

        if (isDownload && !share.AllowsDownload())
        {
            throw new ForbiddenAppException("This share link only allows read-only preview.", "share_download_forbidden");
        }

        if (share.RequiresPassword)
        {
            if (string.IsNullOrEmpty(request?.Password))
            {
                throw new UnauthorizedAppException("A password is required to access this shared file.", "share_password_required");
            }

            var verification = _passwordHasher.VerifyHashedPassword(
                PasswordHasherUser,
                share.PasswordHash!,
                request.Password);

            if (verification == PasswordVerificationResult.Failed)
            {
                throw new UnauthorizedAppException("Invalid share password.", "invalid_share_password");
            }
        }

        var stream = await _fileStorage.OpenReadAsync(share.FileItem.StorageKey, cancellationToken);
        share.RecordAccess(now);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new FileDownloadResult(
            stream,
            share.FileItem.OriginalName,
            share.FileItem.ContentType,
            share.FileItem.SizeBytes,
            share.FileItem.Checksum);
    }

    private async Task<DomainFileShare> FindShareByTokenAsync(
        string token,
        bool tracking,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new NotFoundAppException("Share link not found.", "share_not_found");
        }

        var tokenHash = HashToken(token.Trim());
        IQueryable<DomainFileShare> query = _dbContext.FileShares.Include(s => s.FileItem);
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken)
            ?? throw new NotFoundAppException("Share link not found.", "share_not_found");
    }

    private static string GenerateShareToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return $"cv_{WebEncoders.Base64UrlEncode(bytes)}";
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(bytes);
    }

    private static ShareDto ToDto(DomainFileShare s, string fileName, DateTime now) =>
        new(
            s.Id,
            s.FileItemId,
            fileName,
            s.TokenPrefix,
            s.Permission,
            s.RequiresPassword,
            s.ExpiresAtUtc,
            s.MaxAccessCount,
            s.AccessCount,
            s.IsRevoked,
            s.RevokedAtUtc,
            s.IsActiveAt(now),
            s.CreatedAtUtc);
}
