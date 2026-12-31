using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Shared.DTOs;

public sealed record RouteRequestDto(
    Guid WarehouseId,
    Guid StartNodeId,
    IReadOnlyList<Guid> TargetBinIds,
    VehicleMode VehicleMode);

public sealed record WaypointDto(double X, double Y);

public sealed record TurnInstructionDto(
    int Step,
    TurnDirection Direction,
    double DistanceMeters,
    string Text);

public sealed record RouteStopDto(
    Guid BinId,
    string LocationCode,
    Guid RackId,
    int LevelNumber,
    int BayNumber = 1,
    int BaySpan = 1,
    int LevelSpan = 1);

public sealed record RouteResponseDto(
    double TotalDistanceMeters,
    int EstimatedSeconds,
    IReadOnlyList<Guid> EdgeIds,
    IReadOnlyList<WaypointDto> Waypoints,
    IReadOnlyList<TurnInstructionDto> Instructions,
    IReadOnlyList<RouteStopDto> Stops);