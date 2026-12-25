using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Files.DTOs;
using CloudVault.Application.Folders.DTOs;
using CloudVault.Application.Folders.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CloudVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/folders")]
[Produces("application/json")]
public sealed class FoldersController : ControllerBase
{
    private readonly IFolderService _folderService;
    private readonly ICurrentUserService _currentUserService;

    public FoldersController(
        IFolderService folderService,
        ICurrentUserService currentUserService)
    {
        _folderService = folderService;
        _currentUserService = currentUserService;
    }

    [HttpPost]
    [ProducesResponseType<FolderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FolderDto>> Create(
        [FromBody] CreateFolderRequest request,
        [FromServices] IValidator<CreateFolderRequest> validator,
        CancellationToken cancellationToken)
    {
        await ValidateOrThrowAsync(validator, request, cancellationToken);
        var dto = await _folderService.CreateAsync(GetRequiredUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FolderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FolderDto>>> List(
        [FromQuery] Guid? parentFolderId,
        [FromQuery] bool? starredOnly,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var folders = await _folderService.ListAsync(
            GetRequiredUserId(),
            parentFolderId,
            starredOnly,
            search,
            cancellationToken);

        return Ok(folders);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<FolderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FolderDetailsDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var details = await _folderService.GetByIdAsync(GetRequiredUserId(), id, cancellationToken);
        return Ok(details);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<FolderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FolderDto>> Rename(
        Guid id,
        [FromBody] UpdateFolderRequest request,
        [FromServices] IValidator<UpdateFolderRequest> validator,
        CancellationToken cancellationToken)
    {
        await ValidateOrThrowAsync(validator, request, cancellationToken);
        var dto = await _folderService.RenameAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/move")]
    [ProducesResponseType<FolderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FolderDto>> Move(
        Guid id,
        [FromBody] MoveFolderRequest request,
        CancellationToken cancellationToken)
    {
        var dto = await _folderService.MoveAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpPut("{id:guid}/star")]
    [ProducesResponseType<FolderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FolderDto>> SetStarred(
        Guid id,
        [FromBody] SetStarredRequest request,
        CancellationToken cancellationToken)
    {
        var dto = await _folderService.SetStarredAsync(GetRequiredUserId(), id, request, cancellationToken);
        return Ok(dto);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _folderService.SoftDeleteAsync(GetRequiredUserId(), id, cancellationToken);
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
