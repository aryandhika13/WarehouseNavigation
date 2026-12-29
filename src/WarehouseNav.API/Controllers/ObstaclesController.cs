using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WarehouseNav.Application.Features.Obstacles;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Controllers;

[ApiController]
[Route("api/obstacles")]
[Authorize]
public sealed class ObstaclesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Admin,Supervisor,Operator")]
    [ProducesResponseType(typeof(ObstacleEventDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateObstacleDto request, CancellationToken ct)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var result = await sender.Send(
            new CreateObstacleCommand(request.WarehouseId, request.EdgeId, request.NodeId, userId, request.Reason),
            ct);

        return CreatedAtAction(nameof(Create), new { id = result.ObstacleId }, result);
    }

    [HttpPatch("{id:guid}/resolve")]
    [Authorize(Roles = "Admin,Supervisor")]
    [ProducesResponseType(typeof(ObstacleEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new ResolveObstacleCommand(id), ct);
        return Ok(result);
    }
}