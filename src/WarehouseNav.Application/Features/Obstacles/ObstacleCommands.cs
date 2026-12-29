using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Domain.Entities;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Features.Obstacles;

public sealed record CreateObstacleCommand(
    Guid WarehouseId,
    Guid? EdgeId,
    Guid? NodeId,
    Guid ReportedByUserId,
    string Reason) : IRequest<ObstacleEventDto>;

public sealed class CreateObstacleCommandValidator : AbstractValidator<CreateObstacleCommand>
{
    public CreateObstacleCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.ReportedByUserId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
        RuleFor(x => x)
            .Must(x => x.EdgeId.HasValue || x.NodeId.HasValue)
            .WithMessage("EdgeId atau NodeId harus diisi minimal salah satu.");
    }
}

public sealed class CreateObstacleCommandHandler(
    IWarehouseNavDbContext db,
    IWarehouseGraphCache graphCache,
    IWarehouseRealtimeNotifier realtimeNotifier) : IRequestHandler<CreateObstacleCommand, ObstacleEventDto>
{
    public async Task<ObstacleEventDto> Handle(CreateObstacleCommand request, CancellationToken ct)
    {
        if (request.EdgeId.HasValue)
        {
            var edge = await db.NavEdges.FirstOrDefaultAsync(
                e => e.Id == request.EdgeId.Value && e.WarehouseId == request.WarehouseId, ct)
                ?? throw new KeyNotFoundException($"NavEdge '{request.EdgeId}' tidak ditemukan.");
            edge.SetBlocked(true);
        }

        if (request.NodeId.HasValue)
        {
            var node = await db.NavNodes.FirstOrDefaultAsync(
                n => n.Id == request.NodeId.Value && n.WarehouseId == request.WarehouseId, ct)
                ?? throw new KeyNotFoundException($"NavNode '{request.NodeId}' tidak ditemukan.");
            node.SetWalkable(false);
        }

        var obstacle = new Obstacle(
            Guid.NewGuid(),
            request.WarehouseId,
            request.EdgeId,
            request.NodeId,
            request.ReportedByUserId,
            request.Reason);

        db.Obstacles.Add(obstacle);
        await db.SaveChangesAsync(ct);

        if (request.EdgeId.HasValue)
            await graphCache.SetEdgeBlockedAsync(request.WarehouseId, request.EdgeId.Value, true, publishToRedis: true, ct);

        if (request.NodeId.HasValue)
            await graphCache.SetNodeWalkableAsync(request.WarehouseId, request.NodeId.Value, false, publishToRedis: true, ct);

        var evt = new ObstacleEventDto(
            obstacle.Id, obstacle.WarehouseId, obstacle.EdgeId, obstacle.NodeId,
            obstacle.Reason, obstacle.Status, obstacle.ReportedAt, obstacle.ResolvedAt);

        await realtimeNotifier.NotifyObstacleUpdatedAsync(evt, ct);
        return evt;
    }
}

public sealed record ResolveObstacleCommand(Guid ObstacleId) : IRequest<ObstacleEventDto>;

public sealed class ResolveObstacleCommandHandler(
    IWarehouseNavDbContext db,
    IWarehouseGraphCache graphCache,
    IWarehouseRealtimeNotifier realtimeNotifier) : IRequestHandler<ResolveObstacleCommand, ObstacleEventDto>
{
    public async Task<ObstacleEventDto> Handle(ResolveObstacleCommand request, CancellationToken ct)
    {
        var obstacle = await db.Obstacles.FirstOrDefaultAsync(o => o.Id == request.ObstacleId, ct)
            ?? throw new KeyNotFoundException($"Obstacle '{request.ObstacleId}' tidak ditemukan.");

        if (obstacle.Status == ObstacleStatus.Resolved)
        {
            return new ObstacleEventDto(
                obstacle.Id, obstacle.WarehouseId, obstacle.EdgeId, obstacle.NodeId,
                obstacle.Reason, obstacle.Status, obstacle.ReportedAt, obstacle.ResolvedAt);
        }

        obstacle.Resolve();
        await db.SaveChangesAsync(ct);

        if (obstacle.EdgeId.HasValue)
        {
            var hasOtherActive = await db.Obstacles.AnyAsync(
                o => o.Id != obstacle.Id && o.EdgeId == obstacle.EdgeId && o.Status == ObstacleStatus.Active, ct);

            if (!hasOtherActive)
            {
                var edge = await db.NavEdges.FirstOrDefaultAsync(e => e.Id == obstacle.EdgeId.Value, ct);
                if (edge is not null)
                {
                    edge.SetBlocked(false);
                    await db.SaveChangesAsync(ct);
                }

                await graphCache.SetEdgeBlockedAsync(obstacle.WarehouseId, obstacle.EdgeId.Value, false, publishToRedis: true, ct);
            }
        }

        if (obstacle.NodeId.HasValue)
        {
            var hasOtherActive = await db.Obstacles.AnyAsync(
                o => o.Id != obstacle.Id && o.NodeId == obstacle.NodeId && o.Status == ObstacleStatus.Active, ct);

            if (!hasOtherActive)
            {
                var node = await db.NavNodes.FirstOrDefaultAsync(n => n.Id == obstacle.NodeId.Value, ct);
                if (node is not null)
                {
                    node.SetWalkable(true);
                    await db.SaveChangesAsync(ct);
                }

                await graphCache.SetNodeWalkableAsync(obstacle.WarehouseId, obstacle.NodeId.Value, true, publishToRedis: true, ct);
            }
        }

        var evt = new ObstacleEventDto(
            obstacle.Id, obstacle.WarehouseId, obstacle.EdgeId, obstacle.NodeId,
            obstacle.Reason, obstacle.Status, obstacle.ReportedAt, obstacle.ResolvedAt);

        await realtimeNotifier.NotifyObstacleUpdatedAsync(evt, ct);
        return evt;
    }
}