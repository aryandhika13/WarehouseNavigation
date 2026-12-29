using WarehouseNav.Application.Common.Exceptions;
using WarehouseNav.Application.Common.Models;
using WarehouseNav.Application.Routing;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Tests;

public sealed class RoutingEngineTests
{
    private readonly AStarPathfinder _pathfinder = new();
    private readonly TurnInstructionGenerator _turnGenerator = new();
    private readonly MapMatchingService _mapMatcher = new();

    [Fact]
    public void AStar_OneWayAisle_ForkliftDetours_PickerTakesDirectReversePath()
    {
        var whId = Guid.NewGuid();
        var nA = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Intersection, "A", null, true);
        var nB = new GraphNode(Guid.NewGuid(), 0, 10, NodeType.Intersection, "B", null, true);
        var nC = new GraphNode(Guid.NewGuid(), 10, 0, NodeType.Intersection, "C", null, true);
        var nD = new GraphNode(Guid.NewGuid(), 10, 10, NodeType.Intersection, "D", null, true);

        // A -> B adalah one-way (hanya boleh turun), jalur balik via B -> D -> C -> A (30m)
        var edges = new[]
        {
            new GraphEdge(Guid.NewGuid(), nA.Id, nB.Id, 10, IsOneWay: true,  MaxWidthMeters: 3.0, CongestionWeight: 1.0, "Lorong A1", false),
            new GraphEdge(Guid.NewGuid(), nB.Id, nD.Id, 10, IsOneWay: false, MaxWidthMeters: 3.0, CongestionWeight: 1.0, "Koridor Bawah", false),
            new GraphEdge(Guid.NewGuid(), nD.Id, nC.Id, 10, IsOneWay: false, MaxWidthMeters: 3.0, CongestionWeight: 1.0, "Lorong A2", false),
            new GraphEdge(Guid.NewGuid(), nC.Id, nA.Id, 10, IsOneWay: false, MaxWidthMeters: 3.0, CongestionWeight: 1.0, "Koridor Atas", false)
        };

        var graph = new WarehouseGraphSnapshot(whId, [nA, nB, nC, nD], edges);

        // Dari B ke A:
        var pickerPath = _pathfinder.FindPath(graph, nB.Id, nA.Id, VehicleMode.Picker);
        var forkliftPath = _pathfinder.FindPath(graph, nB.Id, nA.Id, VehicleMode.Forklift);

        Assert.Equal(10, pickerPath.TotalDistanceMeters);
        Assert.Equal(30, forkliftPath.TotalDistanceMeters);
    }

    [Fact]
    public void AStar_MaxWidthConstraint_ForkliftSkipsNarrowAisle()
    {
        var whId = Guid.NewGuid();
        var start = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Staging, "Start", null, true);
        var mid = new GraphNode(Guid.NewGuid(), 5, 10, NodeType.Aisle, "Mid", null, true);
        var goal = new GraphNode(Guid.NewGuid(), 10, 0, NodeType.RackAccess, "Goal", null, true);

        var edges = new[]
        {
            // Jalur langsung sempit (1.5m < 2.5m untuk Forklift)
            new GraphEdge(Guid.NewGuid(), start.Id, goal.Id, 10, false, MaxWidthMeters: 1.5, 1.0, "Lorong Sempit", false),
            // Jalur memutar lebar (3.2m)
            new GraphEdge(Guid.NewGuid(), start.Id, mid.Id, 12, false, MaxWidthMeters: 3.2, 1.0, "Koridor Lebar", false),
            new GraphEdge(Guid.NewGuid(), mid.Id, goal.Id, 12, false, MaxWidthMeters: 3.2, 1.0, "Koridor Lebar", false)
        };

        var graph = new WarehouseGraphSnapshot(whId, [start, mid, goal], edges);

        var pickerPath = _pathfinder.FindPath(graph, start.Id, goal.Id, VehicleMode.Picker);
        var forkliftPath = _pathfinder.FindPath(graph, start.Id, goal.Id, VehicleMode.Forklift);

        Assert.Equal(10, pickerPath.TotalDistanceMeters);
        Assert.Equal(24, forkliftPath.TotalDistanceMeters);
    }

    [Fact]
    public void AStar_BlockedEdge_ThrowsRouteNotFoundException()
    {
        var whId = Guid.NewGuid();
        var n1 = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Staging, "N1", null, true);
        var n2 = new GraphNode(Guid.NewGuid(), 5, 0, NodeType.RackAccess, "N2", null, true);
        var e1 = new GraphEdge(Guid.NewGuid(), n1.Id, n2.Id, 5, false, 3.0, 1.0, "A1", IsBlocked: true);

        var graph = new WarehouseGraphSnapshot(whId, [n1, n2], [e1]);

        Assert.Throws<RouteNotFoundException>(() =>
            _pathfinder.FindPath(graph, n1.Id, n2.Id, VehicleMode.Picker));
    }

    [Fact]
    public void MultiStopOptimizer_NearestNeighborAnd2Opt_ReordersToShorterTour()
    {
        // Garis lurus: Start(0,0) - N1(5,0) - N2(10,0) - N3(20,0)
        // Input target sengaja diacak: [N3, N1, N2] -> optimal harus [N1, N2, N3] (total 20m)
        var whId = Guid.NewGuid();
        var start = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Staging, "Start", null, true);
        var n1 = new GraphNode(Guid.NewGuid(), 5, 0, NodeType.RackAccess, "N1", null, true);
        var n2 = new GraphNode(Guid.NewGuid(), 10, 0, NodeType.RackAccess, "N2", null, true);
        var n3 = new GraphNode(Guid.NewGuid(), 20, 0, NodeType.RackAccess, "N3", null, true);

        var edges = new[]
        {
            new GraphEdge(Guid.NewGuid(), start.Id, n1.Id, 5, false, 3.0, 1.0, "Main", false),
            new GraphEdge(Guid.NewGuid(), n1.Id, n2.Id, 5, false, 3.0, 1.0, "Main", false),
            new GraphEdge(Guid.NewGuid(), n2.Id, n3.Id, 10, false, 3.0, 1.0, "Main", false)
        };

        var graph = new WarehouseGraphSnapshot(whId, [start, n1, n2, n3], edges);
        var optimizer = new MultiStopRouteOptimizer(_pathfinder);

        var targets = new[]
        {
            new TargetStopInput(Guid.NewGuid(), "A03-B01-L1", Guid.NewGuid(), 1, n3.Id),
            new TargetStopInput(Guid.NewGuid(), "A01-B01-L1", Guid.NewGuid(), 1, n1.Id),
            new TargetStopInput(Guid.NewGuid(), "A02-B01-L1", Guid.NewGuid(), 1, n2.Id)
        };

        var result = optimizer.OptimizeAndCompute(graph, start.Id, targets, VehicleMode.Forklift);

        Assert.Equal(20, result.TotalDistanceMeters);
        Assert.Equal(["A01-B01-L1", "A02-B01-L1", "A03-B01-L1"], result.OrderedStops.Select(s => s.LocationCode));
    }

    [Fact]
    public void TurnInstructionGenerator_GeneratesRightTurnInIndonesian()
    {
        var n1 = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Staging, "Start", null, true);
        var n2 = new GraphNode(Guid.NewGuid(), 10, 0, NodeType.Intersection, "Turn", null, true);
        var n3 = new GraphNode(Guid.NewGuid(), 10, 8, NodeType.RackAccess, "Goal", null, true);

        var e1 = new GraphEdge(Guid.NewGuid(), n1.Id, n2.Id, 10, false, 3.0, 1.0, "Koridor Utara", false);
        var e2 = new GraphEdge(Guid.NewGuid(), n2.Id, n3.Id, 8, false, 3.0, 1.0, "Lorong A1", false);

        var stops = new Dictionary<Guid, List<string>> { [n3.Id] = ["A01-B01-L1"] };
        var instructions = _turnGenerator.Generate([n1, n2, n3], [e1, e2], stops);

        Assert.Equal(2, instructions.Count);
        Assert.Equal(TurnDirection.Straight, instructions[0].Direction);
        Assert.Equal(TurnDirection.Right, instructions[1].Direction);
        Assert.Contains("Belok kanan", instructions[1].Text);
        Assert.Contains("A01-B01-L1", instructions[1].Text);
    }

    [Fact]
    public void MapMatchingService_ProjectsRawPointOrthogonallyOntoNearestEdge()
    {
        var whId = Guid.NewGuid();
        var n1 = new GraphNode(Guid.NewGuid(), 0, 0, NodeType.Aisle, "N1", null, true);
        var n2 = new GraphNode(Guid.NewGuid(), 10, 0, NodeType.Aisle, "N2", null, true);
        var e1 = new GraphEdge(Guid.NewGuid(), n1.Id, n2.Id, 10, false, 3.0, 1.0, "Koridor", false);

        var graph = new WarehouseGraphSnapshot(whId, [n1, n2], [e1]);

        var snapped = _mapMatcher.SnapToNearestEdge(graph, rawX: 4.2, rawY: 2.5);

        Assert.Equal(e1.Id, snapped.NearestEdgeId);
        Assert.Equal(n1.Id, snapped.NearestNodeId);
        Assert.Equal(4.2, snapped.SnappedX, precision: 3);
        Assert.Equal(0.0, snapped.SnappedY, precision: 3);
        Assert.Equal(2.5, snapped.OffsetDistanceMeters, precision: 3);
    }
}