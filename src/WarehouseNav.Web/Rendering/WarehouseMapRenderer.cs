using System.Globalization;
using System.Text.RegularExpressions;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Web.Rendering;

public sealed partial class WarehouseMapRenderer
{
    public const double LevelHeightMeters = 1.2;

    [GeneratedRegex(@"-B(?<bay>\d{2})-L(?<level>\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex BayLevelRegex();

    public MapHitResult HitTest(float screenX, float screenY, MapCameraController camera, WarehouseMapRenderState state)
    {
        var (wx, wy) = camera.ScreenToWorld(screenX, screenY, state.IsIsometric);
        var map = state.Map;
        if (map is null)
            return new MapHitResult(MapHitType.None, null, null, null, wx, wy);

        // 1. Prioritas klik Node
        if (state.ShowNodesAndEdges)
        {
            foreach (var node in map.Nodes)
            {
                var p = camera.WorldToScreen(node.PosX, node.PosY, state.IsIsometric);
                var distPx = Hypot(screenX - p.X, screenY - p.Y);
                if (distPx <= Math.Max(10f, camera.Zoom * 0.45f))
                    return new MapHitResult(MapHitType.Node, null, null, node.Id, wx, wy);
            }
        }

        // 2. Cek klik Rak
        foreach (var rack in map.Racks)
        {
            if (wx >= rack.PosX && wx <= rack.PosX + rack.WidthMeters &&
                wy >= rack.PosY && wy <= rack.PosY + rack.HeightMeters)
            {
                return new MapHitResult(MapHitType.Rack, rack.Id, null, null, wx, wy);
            }
        }

        // 3. Cek klik Edge (<= 10px)
        if (state.ShowNodesAndEdges)
        {
            var nodeLookup = map.Nodes.ToDictionary(n => n.Id);
            Guid? bestEdge = null;
            var bestDist = 10f;

            foreach (var edge in map.Edges)
            {
                if (!nodeLookup.TryGetValue(edge.FromNodeId, out var n1) ||
                    !nodeLookup.TryGetValue(edge.ToNodeId, out var n2))
                    continue;

                var p1 = camera.WorldToScreen(n1.PosX, n1.PosY, state.IsIsometric);
                var p2 = camera.WorldToScreen(n2.PosX, n2.PosY, state.IsIsometric);
                var d = DistancePointToSegment(screenX, screenY, p1.X, p1.Y, p2.X, p2.Y);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestEdge = edge.Id;
                }
            }

            if (bestEdge.HasValue)
                return new MapHitResult(MapHitType.Edge, null, bestEdge, null, wx, wy);
        }

        return new MapHitResult(MapHitType.None, null, null, null, wx, wy);
    }

    public static int ExtractBayNumber(string locationCode)
    {
        var match = BayLevelRegex().Match(locationCode);
        return match.Success && int.TryParse(match.Groups["bay"].Value, out var bay) ? bay : 1;
    }

    public static string Fmt(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string PointsAttr(params Point2F[] pts) =>
        string.Join(" ", pts.Select(p => $"{Fmt(p.X)},{Fmt(p.Y)}"));

    public static string ArrowPoints(Point2F from, Point2F to, float tipX, float tipY, float size = 7f)
    {
        var angle = MathF.Atan2(to.Y - from.Y, to.X - from.X);
        var a1 = angle + (MathF.PI * 0.8f);
        var a2 = angle - (MathF.PI * 0.8f);

        var p1 = new Point2F(tipX, tipY);
        var p2 = new Point2F(tipX + (MathF.Cos(a1) * size), tipY + (MathF.Sin(a1) * size));
        var p3 = new Point2F(tipX + (MathF.Cos(a2) * size), tipY + (MathF.Sin(a2) * size));
        return PointsAttr(p1, p2, p3);
    }

    private static float DistancePointToSegment(float px, float py, float x1, float y1, float x2, float y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var lenSq = (dx * dx) + (dy * dy);
        if (lenSq < 1e-6f)
            return Hypot(px - x1, py - y1);

        var t = Math.Clamp((((px - x1) * dx) + ((py - y1) * dy)) / lenSq, 0f, 1f);
        return Hypot(px - (x1 + (t * dx)), py - (y1 + (t * dy)));
    }

    private static float Hypot(float dx, float dy) => MathF.Sqrt((dx * dx) + (dy * dy));
}