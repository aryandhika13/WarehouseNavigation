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

    [HttpPost("bins/{binId:guid}/stock")]
    [Authorize(Roles = "Admin,Supervisor,Operator")]
    [ProducesResponseType(typeof(BinCapacityInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AdjustBinStock(
        Guid binId,
        [FromBody] AdjustBinStockRequestDto request,
        CancellationToken ct)
    {
        var result = await sender.Send(new AdjustBinStockCommand(binId, request.SkuItemId, request.QuantityDelta), ct);
        return Ok(result);
    }
}