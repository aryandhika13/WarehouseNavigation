using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Web.Rendering;

public enum MapHitType
{
    None,
    Rack,
    Edge,
    Node
}

public sealed record MapHitResult(
    MapHitType Type,
    Guid? RackId,
    Guid? EdgeId,
    Guid? NodeId,
    double WorldX,
    double WorldY,
    int? Bay = null,
    int? Level = null);

public sealed class WarehouseMapRenderState
{
    public WarehouseMapDto? Map { get; set; }
    public RouteResponseDto? ActiveRoute { get; set; }
    public bool IsIsometric { get; set; }
    public bool ShowGrid { get; set; } = true;
    public bool ShowNodesAndEdges { get; set; } = true;
    public bool ShowZoneFloorLabels { get; set; } = true;

    public Guid? StartNodeId { get; set; }
    public Guid? SelectedRackId { get; set; }
    public int? SelectedBay { get; set; }
    public int? SelectedLevel { get; set; }
    public Guid? SelectedEdgeId { get; set; }
    public Guid? SelectedNodeId { get; set; }

    // Highlight error dari GraphConnectivityValidator di Admin Editor
    public HashSet<Guid> InvalidNodeIds { get; set; } = [];
    public HashSet<Guid> InvalidRackIds { get; set; } = [];

    // Fase animasi marching ants (diupdate via timer)
    public float AnimationPhase { get; set; }

    public Guid? CurrentUserId { get; set; }
    public VehicleMode ActiveVehicleMode { get; set; } = VehicleMode.ReachTruck;
    public Dictionary<Guid, OperatorPositionDto> LiveOperators { get; } = [];
}