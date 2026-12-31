using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Exceptions;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Application.Routing;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Features.Navigation;

public sealed record ComputeRouteCommand(
    Guid WarehouseId,
    Guid StartNodeId,
    IReadOnlyList<Guid> TargetBinIds,
    VehicleMode VehicleMode) : IRequest<RouteResponseDto>;

public sealed class ComputeRouteCommandValidator : AbstractValidator<ComputeRouteCommand>
{
    public ComputeRouteCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.StartNodeId).NotEmpty();
        RuleFor(x => x.TargetBinIds)
            .NotEmpty().WithMessage("Minimal satu targetBinId harus diisi.")
            .Must(list => list.Count <= 30).WithMessage("Maksimal 30 target bin per permintaan rute.");
        RuleFor(x => x.VehicleMode).IsInEnum();
    }
}

public sealed class ComputeRouteCommandHandler(
    IWarehouseNavDbContext db,
    IWarehouseGraphCache graphCache,
    IMultiStopRouteOptimizer routeOptimizer,
    ITurnInstructionGenerator instructionGenerator) : IRequestHandler<ComputeRouteCommand, RouteResponseDto>
{
    public async Task<RouteResponseDto> Handle(ComputeRouteCommand request, CancellationToken ct)
    {
        var distinctBinIds = request.TargetBinIds.Distinct().ToList();

        var bins = await db.StorageBins
            .AsNoTracking()
            .Where(b => distinctBinIds.Contains(b.Id) &&
                        b.IsActive &&
                        b.Rack != null &&
                        b.Rack.WarehouseId == request.WarehouseId)
            .Select(b => new TargetStopInput(
                b.Id,
                b.LocationCode,
                b.RackId,
                b.LevelNumber,
                b.Rack!.AccessNodeId,
                b.BayNumber,
                b.BaySpan,
                b.LevelSpan))
            .ToListAsync(ct);

        if (bins.Count != distinctBinIds.Count)
        {
            var foundIds = bins.Select(b => b.BinId).ToHashSet();
            var missing = distinctBinIds.Where(id => !foundIds.Contains(id));
            throw new RouteNotFoundException($"StorageBin tidak ditemukan atau tidak aktif: {string.Join(", ", missing)}");
        }

        var graph = await graphCache.GetGraphAsync(request.WarehouseId, ct);
        var path = routeOptimizer.OptimizeAndCompute(graph, request.StartNodeId, bins, request.VehicleMode);
        var instructions = instructionGenerator.Generate(path.Nodes, path.Edges, path.StopLabelsByNodeId);

        var profile = VehicleRoutingProfile.GetProfile(request.VehicleMode);
        var estimatedSeconds = (int)Math.Ceiling(path.TotalDistanceMeters / profile.AverageSpeedMetersPerSecond);

        return new RouteResponseDto(
            TotalDistanceMeters: path.TotalDistanceMeters,
            EstimatedSeconds: estimatedSeconds,
            EdgeIds: path.Edges.Select(e => e.Id).ToList(),
            Waypoints: path.Nodes.Select(n => new WaypointDto(n.X, n.Y)).ToList(),
            Instructions: instructions,
            Stops: path.OrderedStops);
    }
}