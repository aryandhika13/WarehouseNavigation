using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WarehouseNav.Application.Features.Inventory;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize]
public sealed class InventoryController(ISender sender) : ControllerBase
{
    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<InventorySearchResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] Guid warehouseId, [FromQuery] string q, CancellationToken ct)
    {
        var results = await sender.Send(new SearchInventoryQuery(warehouseId, q), ct);
        return Ok(results);
    }
}