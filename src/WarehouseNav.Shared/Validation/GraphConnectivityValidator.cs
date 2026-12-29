using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Shared.Validation;

public sealed record GraphValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public static class GraphConnectivityValidator
{
    public static GraphValidationResult Validate(
        IReadOnlyList<NavNodeDto> nodes,
        IReadOnlyList<NavEdgeDto> edges,
        IReadOnlyList<RackDto> racks)
    {
        var errors = new List<string>();
        var nodeMap = new Dictionary<Guid, NavNodeDto>();

        // 1. Cek duplikat ID node & QrCode
        var qrCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes)
        {
            if (!nodeMap.TryAdd(node.Id, node))
                errors.Add($"Duplikat NavNode Id ditemukan: {node.Id}.");

            if (!string.IsNullOrWhiteSpace(node.QrCode) && !qrCodes.Add(node.QrCode.Trim()))
                errors.Add($"Duplikat QrCode '{node.QrCode}' pada node {node.Id}.");
        }

        // 2. Validasi edges & bangun adjacency list (undirected untuk cek konektivitas fisik)
        var adjacency = nodes.ToDictionary(n => n.Id, _ => new HashSet<Guid>());

        foreach (var edge in edges)
        {
            if (edge.FromNodeId == edge.ToNodeId)
                errors.Add($"Edge {edge.Id} tidak valid: FromNodeId dan ToNodeId sama ({edge.FromNodeId}).");

            if (edge.DistanceMeters <= 0)
                errors.Add($"Edge {edge.Id} tidak valid: DistanceMeters harus > 0.");

            if (edge.MaxWidthMeters <= 0)
                errors.Add($"Edge {edge.Id} tidak valid: MaxWidthMeters harus > 0.");

            var hasFrom = nodeMap.ContainsKey(edge.FromNodeId);
            var hasTo = nodeMap.ContainsKey(edge.ToNodeId);

            if (!hasFrom)
                errors.Add($"Edge {edge.Id} merujuk FromNodeId yang tidak ada: {edge.FromNodeId}.");

            if (!hasTo)
                errors.Add($"Edge {edge.Id} merujuk ToNodeId yang tidak ada: {edge.ToNodeId}.");

            if (hasFrom && hasTo && edge.FromNodeId != edge.ToNodeId)
            {
                adjacency[edge.FromNodeId].Add(edge.ToNodeId);
                adjacency[edge.ToNodeId].Add(edge.FromNodeId);
            }
        }

        // 3. Cek orphan node & keterhubungan komponen utama (BFS)
        var walkableNodes = nodes.Where(n => n.IsWalkable).ToList();
        foreach (var node in walkableNodes)
        {
            if (adjacency[node.Id].Count == 0)
                errors.Add($"Orphan node terdeteksi: Node {node.Id} ({node.Label ?? node.NodeType.ToString()}) tidak terhubung ke edge mana pun.");
        }

        if (walkableNodes.Count > 1)
        {
            var visited = new HashSet<Guid>();
            var queue = new Queue<Guid>();
            var startId = walkableNodes[0].Id;

            visited.Add(startId);
            queue.Enqueue(startId);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var neighbor in adjacency[current])
                {
                    if (nodeMap.TryGetValue(neighbor, out var neighborNode) &&
                        neighborNode.IsWalkable &&
                        visited.Add(neighbor))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            var disconnectedCount = walkableNodes.Count(n => !visited.Contains(n.Id));
            if (disconnectedCount > 0)
                errors.Add($"Graph terpecah: {disconnectedCount} walkable node tidak terhubung ke komponen utama.");
        }

        // 4. Validasi rak: AccessNodeId wajib valid & walkable, kode rak unik
        var rackCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rack in racks)
        {
            if (!rackCodes.Add(rack.Code.Trim()))
                errors.Add($"Duplikat kode rak '{rack.Code}'.");

            if (rack.AccessNodeId == Guid.Empty || !nodeMap.TryGetValue(rack.AccessNodeId, out var accessNode))
            {
                errors.Add($"Rak '{rack.Code}' memiliki AccessNodeId yang tidak valid ({rack.AccessNodeId}).");
            }
            else if (!accessNode.IsWalkable)
            {
                errors.Add($"Rak '{rack.Code}' menunjuk ke AccessNodeId ({rack.AccessNodeId}) yang tidak walkable.");
            }
        }

        return new GraphValidationResult(errors.Count == 0, errors);
    }
}