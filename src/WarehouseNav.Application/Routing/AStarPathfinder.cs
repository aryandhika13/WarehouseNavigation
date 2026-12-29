using WarehouseNav.Application.Common.Exceptions;
using WarehouseNav.Application.Common.Models;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Routing;

public sealed record PathSegmentResult(
    IReadOnlyList<GraphNode> Nodes,
    IReadOnlyList<GraphEdge> Edges,
    double TotalDistanceMeters,
    double WeightedCost);

public interface IAStarPathfinder
{
    PathSegmentResult FindPath(
        WarehouseGraphSnapshot graph,
        Guid startNodeId,
        Guid targetNodeId,
        VehicleMode vehicleMode);
}

public sealed class AStarPathfinder : IAStarPathfinder
{
    public PathSegmentResult FindPath(
        WarehouseGraphSnapshot graph,
        Guid startNodeId,
        Guid targetNodeId,
        VehicleMode vehicleMode)
    {
        if (!graph.Nodes.TryGetValue(startNodeId, out var startNode))
            throw new RouteNotFoundException($"Node awal '{startNodeId}' tidak ditemukan pada gudang.");

        if (!graph.Nodes.TryGetValue(targetNodeId, out var targetNode))
            throw new RouteNotFoundException($"Node tujuan '{targetNodeId}' tidak ditemukan pada gudang.");

        if (!startNode.IsWalkable)
            throw new RouteNotFoundException($"Node awal '{startNode.Label ?? startNodeId.ToString()}' sedang terblokir/tidak walkable.");

        if (!targetNode.IsWalkable)
            throw new RouteNotFoundException($"Node tujuan '{targetNode.Label ?? targetNodeId.ToString()}' sedang terblokir/tidak walkable.");

        if (startNodeId == targetNodeId)
            return new PathSegmentResult([startNode], [], 0, 0);

        var profile = VehicleRoutingProfile.GetProfile(vehicleMode);

        var openSet = new PriorityQueue<Guid, double>();
        var gScore = new Dictionary<Guid, double> { [startNodeId] = 0 };
        var cameFrom = new Dictionary<Guid, (Guid PrevNodeId, GraphEdge Edge)>();
        var closedSet = new HashSet<Guid>();

        openSet.Enqueue(startNodeId, Heuristic(startNode, targetNode));

        while (openSet.Count > 0)
        {
            var currentId = openSet.Dequeue();
            if (!closedSet.Add(currentId))
                continue;

            if (currentId == targetNodeId)
                return ReconstructPath(graph, startNodeId, targetNodeId, cameFrom, gScore[targetNodeId]);

            if (!graph.Adjacency.TryGetValue(currentId, out var neighbors))
                continue;

            var currentG = gScore[currentId];

            foreach (var incident in neighbors)
            {
                var edge = incident.Edge;
                var nextId = incident.TargetNodeId;

                if (closedSet.Contains(nextId))
                    continue;

                if (!CanTraverse(graph, edge, nextId, incident.IsReverse, profile))
                    continue;

                var stepCost = profile.ApplyCongestionWeight
                    ? edge.DistanceMeters * edge.CongestionWeight
                    : edge.DistanceMeters;

                var tentativeG = currentG + stepCost;

                if (!gScore.TryGetValue(nextId, out var existingG) || tentativeG < existingG)
                {
                    gScore[nextId] = tentativeG;
                    cameFrom[nextId] = (currentId, edge);
                    var fScore = tentativeG + Heuristic(graph.Nodes[nextId], targetNode);
                    openSet.Enqueue(nextId, fScore);
                }
            }
        }

        throw new RouteNotFoundException(
            $"Tidak ditemukan rute yang valid dari '{startNode.Label ?? startNodeId.ToString()}' ke '{targetNode.Label ?? targetNodeId.ToString()}' untuk kendaraan {vehicleMode}.");
    }

    private static bool CanTraverse(
        WarehouseGraphSnapshot graph,
        GraphEdge edge,
        Guid targetNodeId,
        bool isReverse,
        VehicleProfile profile)
    {
        if (edge.IsBlocked)
            return false;

        if (!graph.Nodes.TryGetValue(targetNodeId, out var targetNode) || !targetNode.IsWalkable)
            return false;

        if (profile.EnforceOneWay && edge.IsOneWay && isReverse)
            return false;

        if (edge.MaxWidthMeters < profile.RequiredWidthMeters)
            return false;

        return true;
    }

    // Euclidean distance selalu admissible karena CongestionWeight >= 1.0
    private static double Heuristic(GraphNode a, GraphNode b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static PathSegmentResult ReconstructPath(
        WarehouseGraphSnapshot graph,
        Guid startNodeId,
        Guid targetNodeId,
        Dictionary<Guid, (Guid PrevNodeId, GraphEdge Edge)> cameFrom,
        double weightedCost)
    {
        var nodes = new List<GraphNode>();
        var edges = new List<GraphEdge>();
        var totalDistance = 0.0;

        var curr = targetNodeId;
        while (curr != startNodeId)
        {
            nodes.Add(graph.Nodes[curr]);
            var (prev, edge) = cameFrom[curr];
            edges.Add(edge);
            totalDistance += edge.DistanceMeters;
            curr = prev;
        }

        nodes.Add(graph.Nodes[startNodeId]);
        nodes.Reverse();
        edges.Reverse();

        return new PathSegmentResult(nodes, edges, Math.Round(totalDistance, 2), weightedCost);
    }
}