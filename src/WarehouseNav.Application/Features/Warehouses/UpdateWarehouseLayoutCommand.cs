using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Exceptions;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Domain.Entities;
using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Validation;

namespace WarehouseNav.Application.Features.Warehouses;

public sealed record UpdateWarehouseLayoutCommand(
    Guid WarehouseId,
    UpdateLayoutRequestDto Payload) : IRequest<int>;

public sealed class UpdateWarehouseLayoutCommandValidator : AbstractValidator<UpdateWarehouseLayoutCommand>
{
    public UpdateWarehouseLayoutCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Payload).NotNull();
        RuleFor(x => x.Payload.ExpectedLayoutVersion).GreaterThan(0);
        RuleFor(x => x.Payload.Nodes).NotEmpty().WithMessage("Minimal harus ada 1 NavNode.");
        RuleFor(x => x.Payload.Edges).NotEmpty().WithMessage("Minimal harus ada 1 NavEdge.");
    }
}

public sealed class UpdateWarehouseLayoutCommandHandler(
    IWarehouseNavDbContext db,
    IWarehouseGraphCache graphCache) : IRequestHandler<UpdateWarehouseLayoutCommand, int>
{
    public async Task<int> Handle(UpdateWarehouseLayoutCommand request, CancellationToken ct)
    {
        var dto = request.Payload;

        // 1. Validasi konektivitas graph sebelum menyentuh database
        var validation = GraphConnectivityValidator.Validate(dto.Nodes, dto.Edges, dto.Racks);
        if (!validation.IsValid)
            throw new GraphValidationException(validation.Errors);

        var wh = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == request.WarehouseId, ct)
            ?? throw new KeyNotFoundException($"Warehouse '{request.WarehouseId}' tidak ditemukan.");

        if (wh.LayoutVersion != dto.ExpectedLayoutVersion)
            throw new ConcurrencyConflictException(
                $"Layout sudah berubah di server (versi saat ini: {wh.LayoutVersion}, diharapkan: {dto.ExpectedLayoutVersion}). Muat ulang peta terlebih dahulu.");

        // 2. Replace layout lama dengan layout baru dalam satu unit SaveChangesAsync
        var oldEdges = await db.NavEdges.Where(e => e.WarehouseId == wh.Id).ToListAsync(ct);
        var oldRacks = await db.Racks.Where(r => r.WarehouseId == wh.Id).ToListAsync(ct);
        var oldNodes = await db.NavNodes.Where(n => n.WarehouseId == wh.Id).ToListAsync(ct);
        var oldZones = await db.Zones.Where(z => z.WarehouseId == wh.Id).ToListAsync(ct);

        db.NavEdges.RemoveRange(oldEdges);
        db.Racks.RemoveRange(oldRacks);
        db.NavNodes.RemoveRange(oldNodes);
        db.Zones.RemoveRange(oldZones);
        await db.SaveChangesAsync(ct);

        foreach (var z in dto.Zones)
            db.Zones.Add(new Zone(z.Id, wh.Id, z.Code, z.Name, z.ColorHex, z.PosX, z.PosY, z.WidthMeters, z.HeightMeters));

        foreach (var n in dto.Nodes)
            db.NavNodes.Add(new NavNode(n.Id, wh.Id, new Coordinate2D(n.PosX, n.PosY), n.NodeType, n.Label, n.QrCode, n.IsWalkable));

        foreach (var e in dto.Edges)
            db.NavEdges.Add(new NavEdge(e.Id, wh.Id, e.FromNodeId, e.ToNodeId, e.DistanceMeters, e.IsOneWay, e.MaxWidthMeters, e.CongestionWeight, e.AisleName, e.IsBlocked));

        foreach (var r in dto.Racks)
            db.Racks.Add(new Rack(r.Id, wh.Id, r.ZoneId, r.AccessNodeId, r.Code, r.PosX, r.PosY, r.WidthMeters, r.HeightMeters, r.RotationDeg, r.BayCount, r.LevelCount));

        wh.IncrementLayoutVersion();
        await db.SaveChangesAsync(ct);

        // 3. Reload cache in-memory & broadcast ke Redis Pub/Sub
        await graphCache.ReloadWarehouseGraphAsync(wh.Id, publishToRedis: true, ct);

        return wh.LayoutVersion;
    }
}