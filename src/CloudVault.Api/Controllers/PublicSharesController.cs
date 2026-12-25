using CloudVault.Application.Shares.DTOs;
using CloudVault.Application.Shares.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace CloudVault.Api.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting("auth")]
[Route("api/v1/public/shares")]
[Produces("application/json")]
public sealed class PublicSharesController : ControllerBase
{
    private static readonly HashSet<string> SafeInlineContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/gif", "image/webp", "image/bmp", "image/avif",
        "application/pdf",
        "video/mp4", "video/webm",
        "audio/mpeg", "audio/wav", "audio/ogg", "audio/flac", "audio/aac", "audio/mp4"
    };

    private readonly IShareService _shareService;

    public PublicSharesController(IShareService shareService)
    {
        _shareService = shareService;
    }

    [HttpGet("{token}")]
    [ProducesResponseType<PublicShareInfoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicShareInfoDto>> GetInfo(string token, CancellationToken cancellationToken)
    {
        var info = await _shareService.GetPublicInfoAsync(token, cancellationToken);
        return Ok(info);
    }

    [HttpPost("{token}/access")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Access(
        string token,
        [FromBody] PublicShareAccessRequest? request,
        [FromQuery] bool download = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _shareService.AccessPublicFileAsync(token, request, download, cancellationToken);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";

        var serveInline = !download && SafeInlineContentTypes.Contains(result.ContentType);
        if (serveInline)
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(result.FileName);
            Response.Headers.ContentDisposition = disposition.ToString();
            return File(result.Content, result.ContentType, enableRangeProcessing: true);
        }

        return File(result.Content, result.ContentType, result.FileName, enableRangeProcessing: true);
    }
}
