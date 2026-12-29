using WarehouseNav.Application.Common.Models;

namespace WarehouseNav.Application.Routing;

public sealed record MapMatchResult(
    double SnappedX,
    double SnappedY,
    Guid? NearestEdgeId,
    Guid? NearestNodeId,
    double OffsetDistanceMeters);

public interface IMapMatchingService
{
    MapMatchResult SnapToNearestEdge(WarehouseGraphSnapshot graph, double rawX, double rawY);
}

public sealed class MapMatchingService : IMapMatchingService
{
    public MapMatchResult SnapToNearestEdge(WarehouseGraphSnapshot graph, double rawX, double rawY)
    {
        var bestDistSq = double.PositiveInfinity;
        var bestX = rawX;
        var bestY = rawY;
        Guid? bestEdgeId = null;
        Guid? bestNodeId = null;

        foreach (var edge in graph.Edges.Values)
        {
            if (edge.IsBlocked)
                continue;

            if (!graph.Nodes.TryGetValue(edge.FromNodeId, out var a) ||
                !graph.Nodes.TryGetValue(edge.ToNodeId, out var b))
                continue;

            var abx = b.X - a.X;
            var aby = b.Y - a.Y;
            var abLenSq = (abx * abx) + (aby * aby);

            double t;
            if (abLenSq <= 1e-9)
            {
                t = 0;
            }
            else
            {
                var apx = rawX - a.X;
                var apy = rawY - a.Y;
                t = Math.Clamp(((apx * abx) + (apy * aby)) / abLenSq, 0.0, 1.0);
            }

            var projX = a.X + (t * abx);
            var projY = a.Y + (t * aby);
            var dx = rawX - projX;
            var dy = rawY - projY;
            var distSq = (dx * dx) + (dy * dy);

            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestX = projX;
                bestY = projY;
                bestEdgeId = edge.Id;
                bestNodeId = t < 0.5 ? a.Id : b.Id;
            }
        }

        // Fallback jika tidak ada edge aktif: snap ke node terdekat
        if (bestEdgeId is null)
        {
            foreach (var node in graph.Nodes.Values.Where(n => n.IsWalkable))
            {
                var dx = rawX - node.X;
                var dy = rawY - node.Y;
                var distSq = (dx * dx) + (dy * dy);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestX = node.X;
                    bestY = node.Y;
                    bestNodeId = node.Id;
                }
            }
        }

        return new MapMatchResult(
            Math.Round(bestX, 3),
            Math.Round(bestY, 3),
            bestEdgeId,
            bestNodeId,
            double.IsInfinity(bestDistSq) ? 0 : Math.Round(Math.Sqrt(bestDistSq), 3));
    }
}