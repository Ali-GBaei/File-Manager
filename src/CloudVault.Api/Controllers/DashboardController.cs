using CloudVault.Application.Common.Exceptions;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Dashboard.DTOs;
using CloudVault.Application.Dashboard.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CloudVault.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/dashboard")]
[Produces("application/json")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly ICurrentUserService _currentUserService;

    public DashboardController(IDashboardService dashboardService, ICurrentUserService currentUserService)
    {
        _dashboardService = dashboardService;
        _currentUserService = currentUserService;
    }

    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await _dashboardService.GetSummaryAsync(GetRequiredUserId(), cancellationToken);
        return Ok(summary);
    }

    [HttpGet("storage-usage")]
    [ProducesResponseType<StorageUsageDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StorageUsageDto>> GetStorageUsage(CancellationToken cancellationToken)
    {
        var usage = await _dashboardService.GetStorageUsageAsync(GetRequiredUserId(), cancellationToken);
        return Ok(usage);
    }

    private Guid GetRequiredUserId() =>
        _currentUserService.UserId ?? throw new UnauthorizedAppException("User identity could not be resolved.");
}
