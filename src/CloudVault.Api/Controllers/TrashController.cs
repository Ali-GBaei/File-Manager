using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Trash.DTOs;
using CloudVault.Application.Trash.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CloudVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/trash")]
[Produces("application/json")]
public sealed class TrashController : ControllerBase
{
    private readonly ITrashService _trashService;
    private readonly ICurrentUserService _currentUserService;

    public TrashController(ITrashService trashService, ICurrentUserService currentUserService)
    {
        _trashService = trashService;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TrashItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TrashItemDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _trashService.ListAsync(GetRequiredUserId(), cancellationToken);
        return Ok(items);
    }

    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType<RestoreTrashResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RestoreTrashResult>> Restore(Guid id, CancellationToken cancellationToken)
    {
        var result = await _trashService.RestoreAsync(GetRequiredUserId(), id, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType<EmptyTrashResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmptyTrashResult>> PermanentlyDelete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _trashService.PermanentlyDeleteAsync(GetRequiredUserId(), id, cancellationToken);
        return Ok(result);
    }

    [HttpDelete]
    [ProducesResponseType<EmptyTrashResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EmptyTrashResult>> EmptyTrash(CancellationToken cancellationToken)
    {
        var result = await _trashService.EmptyTrashAsync(GetRequiredUserId(), cancellationToken);
        return Ok(result);
    }

    private Guid GetRequiredUserId() =>
        _currentUserService.UserId ?? throw new UnauthorizedAppException("User identity could not be resolved.");
}
