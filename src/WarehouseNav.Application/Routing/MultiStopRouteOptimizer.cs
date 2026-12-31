using WarehouseNav.Application.Common.Models;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Routing;

public sealed record TargetStopInput(
    Guid BinId,
    string LocationCode,
    Guid RackId,
    int LevelNumber,
    Guid AccessNodeId,
    int BayNumber = 1,
    int BaySpan = 1,
    int LevelSpan = 1);

public sealed record MultiStopPathResult(
    IReadOnlyList<GraphNode> Nodes,
    IReadOnlyList<GraphEdge> Edges,
    double TotalDistanceMeters,
    IReadOnlyList<RouteStopDto> OrderedStops,
    IReadOnlyDictionary<Guid, List<string>> StopLabelsByNodeId);

public interface IMultiStopRouteOptimizer
{
    MultiStopPathResult OptimizeAndCompute(
        WarehouseGraphSnapshot graph,
        Guid startNodeId,
        IReadOnlyList<TargetStopInput> targets,
        VehicleMode vehicleMode);
}

public sealed class MultiStopRouteOptimizer(IAStarPathfinder pathfinder) : IMultiStopRouteOptimizer
{
    public MultiStopPathResult OptimizeAndCompute(
        WarehouseGraphSnapshot graph,
        Guid startNodeId,
        IReadOnlyList<TargetStopInput> targets,
        VehicleMode vehicleMode)
    {
        if (targets.Count == 0)
            throw new ArgumentException("Minimal satu target bin harus disediakan.", nameof(targets));

        // Kelompokkan bin yang berbagi AccessNodeId yang sama
        var stopsByNode = targets
            .GroupBy(t => t.AccessNodeId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var uniqueTargetNodes = stopsByNode.Keys.ToList();

        // Kasus single-stop
        if (uniqueTargetNodes.Count == 1)
        {
            var seg = pathfinder.FindPath(graph, startNodeId, uniqueTargetNodes[0], vehicleMode);
            var orderedStops = stopsByNode[uniqueTargetNodes[0]]
                .Select(ToStopDto)
                .ToList();

            return new MultiStopPathResult(
                seg.Nodes,
                seg.Edges,
                seg.TotalDistanceMeters,
                orderedStops,
                BuildStopLabelMap(stopsByNode));
        }

        // Bangun matriks jarak graf sebenarnya (index 0 = startNodeId, 1..n = target nodes)
        var allPoints = new List<Guid>(uniqueTargetNodes.Count + 1) { startNodeId };
        allPoints.AddRange(uniqueTargetNodes);

        var count = allPoints.Count;
        var pathMatrix = new PathSegmentResult?[count, count];
        var costMatrix = new double[count, count];

        for (var i = 0; i < count; i++)
        {
            for (var j = 1; j < count; j++) // tidak perlu kembali ke start (open tour)
            {
                if (i == j) continue;
                var seg = pathfinder.FindPath(graph, allPoints[i], allPoints[j], vehicleMode);
                pathMatrix[i, j] = seg;
                costMatrix[i, j] = seg.WeightedCost;
            }
        }

        // 1. Nearest-Neighbor untuk urutan awal (dimulai dari index 0)
        var tour = BuildNearestNeighborTour(count, costMatrix);

        // 2. 2-opt local search untuk memperbaiki urutan open-tour
        ImproveWithTwoOpt(tour, costMatrix);

        // 3. Gabungkan segmen rute aktual
        var combinedNodes = new List<GraphNode>();
        var combinedEdges = new List<GraphEdge>();
        var orderedFinalStops = new List<RouteStopDto>();
        var totalDistance = 0.0;

        for (var k = 0; k < tour.Count - 1; k++)
        {
            var fromIdx = tour[k];
            var toIdx = tour[k + 1];
            var segment = pathMatrix[fromIdx, toIdx]!;

            if (combinedNodes.Count == 0)
                combinedNodes.AddRange(segment.Nodes);
            else
                combinedNodes.AddRange(segment.Nodes.Skip(1));

            combinedEdges.AddRange(segment.Edges);
            totalDistance += segment.TotalDistanceMeters;

            var targetNodeId = allPoints[toIdx];
            orderedFinalStops.AddRange(stopsByNode[targetNodeId].Select(ToStopDto));
        }

        return new MultiStopPathResult(
            combinedNodes,
            combinedEdges,
            Math.Round(totalDistance, 2),
            orderedFinalStops,
            BuildStopLabelMap(stopsByNode));
    }

    private static List<int> BuildNearestNeighborTour(int count, double[,] costMatrix)
    {
        var visited = new bool[count];
        var tour = new List<int>(count) { 0 };
        visited[0] = true;

        var current = 0;
        for (var step = 1; step < count; step++)
        {
            var bestNext = -1;
            var bestCost = double.PositiveInfinity;

            for (var candidate = 1; candidate < count; candidate++)
            {
                if (visited[candidate]) continue;
                if (costMatrix[current, candidate] < bestCost)
                {
                    bestCost = costMatrix[current, candidate];
                    bestNext = candidate;
                }
            }

            visited[bestNext] = true;
            tour.Add(bestNext);
            current = bestNext;
        }

        return tour;
    }

    private static void ImproveWithTwoOpt(List<int> tour, double[,] costMatrix)
    {
        var n = tour.Count;
        if (n <= 3) return;

        var improved = true;
        var currentCost = ComputeTourCost(tour, costMatrix);

        while (improved)
        {
            improved = false;
            // Index 0 (startNode) tetap terkunci; evaluasi pembalikan sub-segmen [i..j]
            for (var i = 1; i < n - 1; i++)
            {
                for (var j = i + 1; j < n; j++)
                {
                    var candidate = new List<int>(tour);
                    candidate.Reverse(i, j - i + 1);

                    var candidateCost = ComputeTourCost(candidate, costMatrix);
                    if (candidateCost + 1e-6 < currentCost)
                    {
                        tour.Clear();
                        tour.AddRange(candidate);
                        currentCost = candidateCost;
                        improved = true;
                    }
                }
            }
        }
    }

    private static double ComputeTourCost(IReadOnlyList<int> tour, double[,] costMatrix)
    {
        var total = 0.0;
        for (var i = 0; i < tour.Count - 1; i++)
            total += costMatrix[tour[i], tour[i + 1]];
        return total;
    }

    private static RouteStopDto ToStopDto(TargetStopInput s) =>
        new(s.BinId, s.LocationCode, s.RackId, s.LevelNumber, s.BayNumber, s.BaySpan, s.LevelSpan);

    private static Dictionary<Guid, List<string>> BuildStopLabelMap(Dictionary<Guid, List<TargetStopInput>> stopsByNode) =>
        stopsByNode.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.Select(FormatStopLabel).ToList());

    private static string FormatStopLabel(TargetStopInput s)
    {
        if (s.BaySpan <= 1 && s.LevelSpan <= 1)
            return s.LocationCode;

        var dash = s.LocationCode.IndexOf('-');
        var rackCode = dash > 0 ? s.LocationCode[..dash] : s.LocationCode;
        var bayPart = s.BaySpan > 1 ? $"B{s.BayNumber:D2}–B{s.BayNumber + s.BaySpan - 1:D2}" : $"B{s.BayNumber:D2}";
        var levelPart = s.LevelSpan > 1 ? $"L{s.LevelNumber}–L{s.LevelNumber + s.LevelSpan - 1}" : $"L{s.LevelNumber}";
        return $"{rackCode} ({bayPart} · {levelPart})";
    }
}