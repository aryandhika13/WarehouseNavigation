using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Common.Models;

public sealed record GraphNode(
    Guid Id,
    double X,
    double Y,
    NodeType NodeType,
    string? Label,
    string? QrCode,
    bool IsWalkable);

public sealed record GraphEdge(
    Guid Id,
    Guid FromNodeId,
    Guid ToNodeId,
    double DistanceMeters,
    bool IsOneWay,
    double MaxWidthMeters,
    double CongestionWeight,
    string? AisleName,
    bool IsBlocked);

public sealed record GraphIncidentEdge(
    GraphEdge Edge,
    Guid TargetNodeId,
    bool IsReverse);

public sealed class WarehouseGraphSnapshot
{
    public Guid WarehouseId { get; }
    public IReadOnlyDictionary<Guid, GraphNode> Nodes { get; }
    public IReadOnlyDictionary<Guid, GraphEdge> Edges { get; }
    public IReadOnlyDictionary<Guid, IReadOnlyList<GraphIncidentEdge>> Adjacency { get; }

    public WarehouseGraphSnapshot(
        Guid warehouseId,
        IEnumerable<GraphNode> nodes,
        IEnumerable<GraphEdge> edges)
    {
        WarehouseId = warehouseId;
        var nodeDict = nodes.ToDictionary(n => n.Id);
        var edgeDict = edges.ToDictionary(e => e.Id);
        var adj = nodeDict.Keys.ToDictionary(id => id, _ => new List<GraphIncidentEdge>());

        foreach (var edge in edgeDict.Values)
        {
            if (adj.TryGetValue(edge.FromNodeId, out var fromList))
                fromList.Add(new GraphIncidentEdge(edge, edge.ToNodeId, IsReverse: false));

            if (adj.TryGetValue(edge.ToNodeId, out var toList))
                toList.Add(new GraphIncidentEdge(edge, edge.FromNodeId, IsReverse: true));
        }

        Nodes = nodeDict;
        Edges = edgeDict;
        Adjacency = adj.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<GraphIncidentEdge>)kv.Value);
    }

    public WarehouseGraphSnapshot WithEdgeBlocked(Guid edgeId, bool isBlocked)
    {
        if (!Edges.TryGetValue(edgeId, out var existing) || existing.IsBlocked == isBlocked)
            return this;

        var updatedEdges = Edges.Values.Select(e =>
            e.Id == edgeId ? e with { IsBlocked = isBlocked } : e);

        return new WarehouseGraphSnapshot(WarehouseId, Nodes.Values, updatedEdges);
    }

    public WarehouseGraphSnapshot WithNodeWalkable(Guid nodeId, bool isWalkable)
    {
        if (!Nodes.TryGetValue(nodeId, out var existing) || existing.IsWalkable == isWalkable)
            return this;

        var updatedNodes = Nodes.Values.Select(n =>
            n.Id == nodeId ? n with { IsWalkable = isWalkable } : n);

        return new WarehouseGraphSnapshot(WarehouseId, updatedNodes, Edges.Values);
    }
}