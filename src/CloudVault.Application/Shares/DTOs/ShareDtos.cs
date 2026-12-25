using CloudVault.Domain.Enums;

namespace CloudVault.Application.Shares.DTOs;

public sealed record CreateShareRequest(
    Guid FileItemId,
    SharePermission Permission = SharePermission.ReadAndDownload,
    string? Password = null,
    DateTime? ExpiresAtUtc = null,
    int? MaxAccessCount = null);

public sealed record ShareDto(
    Guid Id,
    Guid FileItemId,
    string FileName,
    string TokenPrefix,
    SharePermission Permission,
    bool RequiresPassword,
    DateTime? ExpiresAtUtc,
    int? MaxAccessCount,
    int AccessCount,
    bool IsRevoked,
    DateTime? RevokedAtUtc,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateShareResponse(
    ShareDto Share,
    string ShareToken);

public sealed record PublicShareInfoDto(
    string FileName,
    string Extension,
    string ContentType,
    FileCategory Category,
    long SizeBytes,
    SharePermission Permission,
    bool RequiresPassword,
    DateTime? ExpiresAtUtc);

public sealed record PublicShareAccessRequest(string? Password = null);
