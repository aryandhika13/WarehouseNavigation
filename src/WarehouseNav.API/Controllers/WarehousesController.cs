using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using WarehouseNav.Application.Features.Warehouses;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Controllers;

[ApiController]
[Route("api/warehouses")]
[Authorize]
public sealed class WarehousesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WarehouseSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var list = await sender.Send(new GetWarehousesQuery(), ct);
        return Ok(list);
    }

    [HttpGet("{id:guid}/map")]
    [ProducesResponseType(typeof(WarehouseMapDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMap(Guid id, CancellationToken ct)
    {
        var map = await sender.Send(new GetWarehouseMapQuery(id), ct);
        if (map is null)
            return NotFound(new { message = $"Warehouse '{id}' tidak ditemukan." });

        var occupiedSig = map.Racks.Sum(r => r.OccupiedSlots?.Sum(s => s.BaySpan + (s.LevelSpan * 10)) ?? 0);
        var etag = $"\"wh-{map.Id:N}-v{map.LayoutVersion}-occ{occupiedSig}\"";
        if (Request.Headers.TryGetValue(HeaderNames.IfNoneMatch, out var incoming) &&
            string.Equals(incoming.ToString(), etag, StringComparison.Ordinal))
        {
            Response.Headers.ETag = etag;
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.ETag = etag;
        return Ok(map);
    }

    [HttpPut("{id:guid}/layout")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateLayout(Guid id, [FromBody] UpdateLayoutRequestDto request, CancellationToken ct)
    {
        var newVersion = await sender.Send(new UpdateWarehouseLayoutCommand(id, request), ct);
        return Ok(new { warehouseId = id, layoutVersion = newVersion });
    }
}