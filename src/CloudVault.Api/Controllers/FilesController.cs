using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Common.Models;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Files.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CloudVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/files")]
[Produces("application/json")]
public sealed class FilesController : ControllerBase
{
    private static readonly HashSet<string> SafeInlineContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/gif", "image/webp", "image/bmp", "image/avif",
        "application/pdf",
        "video/mp4", "video/webm",
        "audio/mpeg", "audio/wav", "audio/ogg", "audio/flac", "audio/aac", "audio/mp4"
    };

    private readonly IFileService _fileService;
    private readonly ICurrentUserService _currentUserService;

    public FilesController(
        IFileService fileService,
        ICurrentUserService currentUserService)
    {
        _fileService = fileService;
        _currentUserService = currentUserService;
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(104_857_600)]
    [RequestFormLimits(MultipartBodyLengthLimit = 104_857_600)]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FileItemDto>> Upload(
        IFormFile file,
        [FromQuery] Guid? folderId,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new ValidationAppException("file", "A non-empty file is required.");
        }

        var userId = GetRequiredUserId();
        await using var stream = file.OpenReadStream();

        var dto = await _fileService.UploadAsync(
            userId,
            folderId,
            new UploadFileInput(file.FileName, file.Length, stream),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPost("upload/batch")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(262_144_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    [ProducesResponseType<BatchUploadResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BatchUploadResult>> UploadBatch(
        IFormFileCollection files,
        [FromQuery] Guid? folderId,
        CancellationToken cancellationToken)
    {
        if (files is null || files.Count == 0)
        {
            throw new ValidationAppException("files", "At least one file is required.");
        }

        var userId = GetRequiredUserId();
        var openedStreams = new List<Stream>(files.Count);

        try
        {
            var inputs = new List<UploadFileInput>(files.Count);
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                openedStreams.Add(stream);
                inputs.Add(new UploadFileInput(file.FileName, file.Length, stream));
            }

            var result = await _fileService.UploadManyAsync(userId, folderId, inputs, cancellationToken);
            return Ok(result);
        }
        finally
        {
            foreach (var stream in openedStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<FileItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<FileItemDto>>> List(
        [FromQuery] FileListQuery query,
        [FromServices] IValidator<FileListQuery> validator,
        CancellationToken cancellationToken)
    {
        await ValidateOrThrowAsync(validator, query, cancellationToken);
        var result = await _fileService.ListAsync(GetRequiredUserId(), query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FileItemDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var dto = await _fileService.GetByIdAsync(GetRequiredUserId(), id, cancellationToken);
        return Ok(dto);
    }

    [HttpGet("{id:guid}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        Guid id,
        [FromQuery] bool inline = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _fileService.DownloadAsync(GetRequiredUserId(), id, cancellationToken);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";

        var serveInline = inline && SafeInlineContentTypes.Contains(result.ContentType);
        if (serveInline)
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(result.FileName);
            Response.Headers.ContentDisposition = disposition.ToString();
            return File(result.Content, result.ContentType, enableRangeProcessing: true);
        }

        return File(result.Content, result.ContentType, result.FileName, enableRangeProcessing: true);
    }

    [HttpPut("{id:guid}/rename")]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FileItemDto>> Rename(
        Guid id,
        [FromBody] RenameFileRequest request,
        [FromServices] IValidator<RenameFileRequest> validator,
        CancellationToken cancellationToken)
    {
        await ValidateOrThrowAsync(validator, request, cancellationToken);
        var dto = await _fileService.RenameAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/move")]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FileItemDto>> Move(
        Guid id,
        [FromBody] MoveFileRequest request,
        CancellationToken cancellationToken)
    {
        var dto = await _fileService.MoveAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/copy")]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FileItemDto>> Copy(
        Guid id,
        [FromBody] CopyFileRequest request,
        [FromServices] IValidator<CopyFileRequest> validator,
        CancellationToken cancellationToken)
    {
        await ValidateOrThrowAsync(validator, request, cancellationToken);
        var dto = await _fileService.CopyAsync(GetRequiredUserId(), id, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:guid}/star")]
    [ProducesResponseType<FileItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FileItemDto>> SetStarred(
        Guid id,
        [FromBody] SetStarredRequest request,
        CancellationToken cancellationToken)
    {
        var dto = await _fileService.SetStarredAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _fileService.SoftDeleteAsync(GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    private Guid GetRequiredUserId() =>
        _currentUserService.UserId ?? throw new UnauthorizedAppException("User identity could not be resolved.");

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            throw new ValidationAppException(errors);
        }
    }
}
