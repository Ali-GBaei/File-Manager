using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Shares.DTOs;
using CloudVault.Application.Shares.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CloudVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/shares")]
[Produces("application/json")]
public sealed class SharesController : ControllerBase
{
    private readonly IShareService _shareService;
    private readonly ICurrentUserService _currentUserService;

    public SharesController(IShareService shareService, ICurrentUserService currentUserService)
    {
        _shareService = shareService;
        _currentUserService = currentUserService;
    }

    [HttpPost]
    [ProducesResponseType<CreateShareResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CreateShareResponse>> Create(
        [FromBody] CreateShareRequest request,
        [FromServices] IValidator<CreateShareRequest> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationAppException(errors);
        }

        var response = await _shareService.CreateAsync(GetRequiredUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ShareDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ShareDto>>> List(CancellationToken cancellationToken)
    {
        var shares = await _shareService.ListAsync(GetRequiredUserId(), cancellationToken);
        return Ok(shares);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        await _shareService.RevokeAsync(GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    private Guid GetRequiredUserId() =>
        _currentUserService.UserId ?? throw new UnauthorizedAppException("User identity could not be resolved.");
}
