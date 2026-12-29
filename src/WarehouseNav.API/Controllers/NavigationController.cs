using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WarehouseNav.Application.Features.Navigation;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Controllers;

[ApiController]
[Route("api/navigation")]
[Authorize]
public sealed class NavigationController(ISender sender) : ControllerBase
{
    [HttpPost("route")]
    [ProducesResponseType(typeof(RouteResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ComputeRoute([FromBody] RouteRequestDto request, CancellationToken ct)
    {
        var route = await sender.Send(
            new ComputeRouteCommand(request.WarehouseId, request.StartNodeId, request.TargetBinIds, request.VehicleMode),
            ct);

        return Ok(route);
    }
}