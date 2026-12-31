using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Shared.DTOs;

public sealed record WarehouseSummaryDto(
    Guid Id,
    string Code,
    string Name,
    double WidthMeters,
    double HeightMeters);

public sealed record ZoneDto(
    Guid Id,
    string Code,
    string Name,
    string ColorHex,
    double PosX,
    double PosY,
    double WidthMeters,
    double HeightMeters);

public sealed record OccupiedSlotDto(
    int BayNumber,
    int LevelNumber,
    int BaySpan = 1,
    int LevelSpan = 1);

public sealed record RackDto(
    Guid Id,
    Guid ZoneId,
    Guid AccessNodeId,
    string Code,
    double PosX,
    double PosY,
    double WidthMeters,
    double HeightMeters,
    double RotationDeg,
    int BayCount,
    int LevelCount,
    IReadOnlyList<OccupiedSlotDto>? OccupiedSlots = null);

public sealed record NavNodeDto(
    Guid Id,
    double PosX,
    double PosY,
    NodeType NodeType,
    string? Label,
    string? QrCode,
    bool IsWalkable);

public sealed record NavEdgeDto(
    Guid Id,
    Guid FromNodeId,
    Guid ToNodeId,
    double DistanceMeters,
    bool IsOneWay,
    double MaxWidthMeters,
    double CongestionWeight,
    string? AisleName,
    bool IsBlocked);

public sealed record WarehouseMapDto(
    Guid Id,
    string Code,
    string Name,
    double WidthMeters,
    double HeightMeters,
    double GridSizeMeters,
    int LayoutVersion,
    IReadOnlyList<ZoneDto> Zones,
    IReadOnlyList<RackDto> Racks,
    IReadOnlyList<NavNodeDto> Nodes,
    IReadOnlyList<NavEdgeDto> Edges);

public sealed record UpdateLayoutRequestDto(
    int ExpectedLayoutVersion,
    IReadOnlyList<ZoneDto> Zones,
    IReadOnlyList<RackDto> Racks,
    IReadOnlyList<NavNodeDto> Nodes,
    IReadOnlyList<NavEdgeDto> Edges);

public sealed record AdjustBinStockRequestDto(
    Guid SkuItemId,
    int QuantityDelta);

public sealed record BinCapacityInfoDto(
    Guid StorageBinId,
    string LocationCode,
    int MaxCapacity,
    int UsedCapacity,
    int RemainingCapacity,
    BinCapacityStatus Status,
    string? CapacityMessage);

public sealed record InventorySearchResultDto(
    Guid SkuItemId,
    string SkuCode,
    string SkuName,
    string? Category,
    string Unit,
    Guid StorageBinId,
    string LocationCode,
    Guid RackId,
    string RackCode,
    int BayNumber,
    int LevelNumber,
    Guid AccessNodeId,
    int Quantity,
    int BaySpan = 1,
    int LevelSpan = 1,
    int MaxCapacity = 100,
    int UsedCapacity = 0,
    int RemainingCapacity = 100,
    BinCapacityStatus CapacityStatus = BinCapacityStatus.Available,
    string? CapacityMessage = null);