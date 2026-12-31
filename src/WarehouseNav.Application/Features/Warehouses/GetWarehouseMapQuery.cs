using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Application.Features.Warehouses;

public sealed record GetWarehouseMapQuery(Guid WarehouseId) : IRequest<WarehouseMapDto?>;

public sealed class GetWarehouseMapQueryHandler(IWarehouseNavDbContext db)
    : IRequestHandler<GetWarehouseMapQuery, WarehouseMapDto?>
{
    public async Task<WarehouseMapDto?> Handle(GetWarehouseMapQuery request, CancellationToken ct)
    {
        var wh = await db.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId, ct);

        if (wh is null)
            return null;

        var zones = await db.Zones
            .AsNoTracking()
            .Where(z => z.WarehouseId == wh.Id)
            .Select(z => new ZoneDto(z.Id, z.Code, z.Name, z.ColorHex, z.PosX, z.PosY, z.WidthMeters, z.HeightMeters))
            .ToListAsync(ct);

        var occupiedRows = await db.BinInventories
            .AsNoTracking()
            .Where(bi => bi.Quantity > 0 &&
                         bi.StorageBin != null &&
                         bi.StorageBin.IsActive &&
                         bi.StorageBin.Rack != null &&
                         bi.StorageBin.Rack.WarehouseId == wh.Id)
            .Select(bi => new
            {
                bi.StorageBin!.RackId,
                bi.StorageBin.BayNumber,
                bi.StorageBin.LevelNumber,
                bi.StorageBin.BaySpan,
                bi.StorageBin.LevelSpan
            })
            .Distinct()
            .ToListAsync(ct);

        var occupiedByRack = occupiedRows
            .GroupBy(x => x.RackId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<OccupiedSlotDto>)g
                    .Select(x => new OccupiedSlotDto(x.BayNumber, x.LevelNumber, x.BaySpan, x.LevelSpan))
                    .ToList());

        var rawRacks = await db.Racks
            .AsNoTracking()
            .Where(r => r.WarehouseId == wh.Id)
            .ToListAsync(ct);

        var racks = rawRacks
            .Select(r => new RackDto(
                r.Id, r.ZoneId, r.AccessNodeId, r.Code,
                r.PosX, r.PosY, r.WidthMeters, r.HeightMeters, r.RotationDeg,
                r.BayCount, r.LevelCount,
                occupiedByRack.TryGetValue(r.Id, out var slots) ? slots : []))
            .ToList();

        var nodes = await db.NavNodes
            .AsNoTracking()
            .Where(n => n.WarehouseId == wh.Id)
            .Select(n => new NavNodeDto(n.Id, n.PosX, n.PosY, n.NodeType, n.Label, n.QrCode, n.IsWalkable))
            .ToListAsync(ct);

        var edges = await db.NavEdges
            .AsNoTracking()
            .Where(e => e.WarehouseId == wh.Id)
            .Select(e => new NavEdgeDto(e.Id, e.FromNodeId, e.ToNodeId, e.DistanceMeters, e.IsOneWay, e.MaxWidthMeters, e.CongestionWeight, e.AisleName, e.IsBlocked))
            .ToListAsync(ct);

        return new WarehouseMapDto(
            wh.Id, wh.Code, wh.Name,
            wh.WidthMeters, wh.HeightMeters, wh.GridSizeMeters,
            wh.LayoutVersion,
            zones, racks, nodes, edges);
    }
}