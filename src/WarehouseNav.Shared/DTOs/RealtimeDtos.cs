using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Shared.DTOs;

public sealed record UpdatePositionDto(
    Guid WarehouseId,
    double? X,
    double? Y,
    string? QrCode,
    VehicleMode VehicleMode);

public sealed record OperatorPositionDto(
    Guid UserId,
    string Username,
    string FullName,
    Guid WarehouseId,
    double X,
    double Y,
    Guid? NearestEdgeId,
    Guid? NearestNodeId,
    VehicleMode VehicleMode,
    DateTimeOffset UpdatedAt);

public sealed record CreateObstacleDto(
    Guid WarehouseId,
    Guid? EdgeId,
    Guid? NodeId,
    string Reason);

public sealed record ObstacleEventDto(
    Guid ObstacleId,
    Guid WarehouseId,
    Guid? EdgeId,
    Guid? NodeId,
    string Reason,
    ObstacleStatus Status,
    DateTimeOffset ReportedAt,
    DateTimeOffset? ResolvedAt);