using WarehouseNav.Application.Common.Models;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Routing;

public interface ITurnInstructionGenerator
{
    IReadOnlyList<TurnInstructionDto> Generate(
        IReadOnlyList<GraphNode> nodes,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyDictionary<Guid, List<string>> stopLabelsByNodeId);
}

public sealed class TurnInstructionGenerator : ITurnInstructionGenerator
{
    public IReadOnlyList<TurnInstructionDto> Generate(
        IReadOnlyList<GraphNode> nodes,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyDictionary<Guid, List<string>> stopLabelsByNodeId)
    {
        var instructions = new List<TurnInstructionDto>();

        if (edges.Count == 0)
        {
            if (nodes.Count > 0 && stopLabelsByNodeId.TryGetValue(nodes[0].Id, out var immediateStops))
            {
                instructions.Add(new TurnInstructionDto(
                    1,
                    TurnDirection.Arrive,
                    0,
                    $"Anda sudah berada di titik tujuan Rak {string.Join(", ", immediateStops)}"));
            }
            return instructions;
        }

        var step = 1;
        var currentDirection = TurnDirection.Straight;
        var currentAisle = edges[0].AisleName ?? "lorong";
        var accumulatedDistance = edges[0].DistanceMeters;

        for (var i = 1; i < edges.Count; i++)
        {
            var prevNode = nodes[i - 1];
            var pivotNode = nodes[i];
            var nextNode = nodes[i + 1];

            var turn = CalculateTurnDirection(prevNode, pivotNode, nextNode);
            var nextAisle = edges[i].AisleName ?? "lorong";
            var hasStopAtPivot = stopLabelsByNodeId.ContainsKey(pivotNode.Id);

            if (turn == TurnDirection.Straight &&
                string.Equals(currentAisle, nextAisle, StringComparison.OrdinalIgnoreCase) &&
                !hasStopAtPivot)
            {
                accumulatedDistance += edges[i].DistanceMeters;
                continue;
            }

            // Tutup segmen sebelumnya
            var stopSuffix = hasStopAtPivot
                ? $" menuju Rak {string.Join(", ", stopLabelsByNodeId[pivotNode.Id])}"
                : string.Empty;

            instructions.Add(new TurnInstructionDto(
                step++,
                currentDirection,
                Math.Round(accumulatedDistance, 1),
                BuildInstructionText(currentDirection, currentAisle, accumulatedDistance, stopSuffix)));

            currentDirection = turn;
            currentAisle = nextAisle;
            accumulatedDistance = edges[i].DistanceMeters;
        }

        // Segmen terakhir menuju tujuan akhir
        var finalNode = nodes[^1];
        var finalSuffix = stopLabelsByNodeId.TryGetValue(finalNode.Id, out var finalStops)
            ? $" menuju Rak {string.Join(", ", finalStops)}"
            : string.Empty;

        instructions.Add(new TurnInstructionDto(
            step,
            currentDirection,
            Math.Round(accumulatedDistance, 1),
            BuildInstructionText(currentDirection, currentAisle, accumulatedDistance, finalSuffix)));

        return instructions;
    }

    private static TurnDirection CalculateTurnDirection(GraphNode a, GraphNode b, GraphNode c)
    {
        var v1x = b.X - a.X;
        var v1y = b.Y - a.Y;
        var v2x = c.X - b.X;
        var v2y = c.Y - b.Y;

        var dot = (v1x * v2x) + (v1y * v2y);
        // Koordinat Kartesius gudang dengan origin (0,0) di kiri-atas (+X kanan, +Y bawah):
        // cross > 0 = belok kanan, cross < 0 = belok kiri
        var cross = (v1x * v2y) - (v1y * v2x);
        var angleDeg = Math.Atan2(cross, dot) * (180.0 / Math.PI);

        if (Math.Abs(angleDeg) < 25.0)
            return TurnDirection.Straight;

        if (Math.Abs(angleDeg) >= 150.0)
            return TurnDirection.UTurn;

        return angleDeg > 0 ? TurnDirection.Right : TurnDirection.Left;
    }

    private static string BuildInstructionText(
        TurnDirection direction,
        string aisleName,
        double distanceMeters,
        string destinationSuffix)
    {
        var dist = Math.Round(distanceMeters, 1);
        var action = direction switch
        {
            TurnDirection.Straight => $"Lurus di {aisleName}",
            TurnDirection.Left => $"Belok kiri ke {aisleName}",
            TurnDirection.Right => $"Belok kanan ke {aisleName}",
            TurnDirection.UTurn => $"Putar balik di {aisleName}",
            TurnDirection.Arrive => $"Tiba di {aisleName}",
            _ => $"Lanjut di {aisleName}"
        };

        return $"{action} sejauh {dist:0.#} m{destinationSuffix}";
    }
}