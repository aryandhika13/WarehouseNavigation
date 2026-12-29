using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Domain.Entities;

public class Obstacle
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? EdgeId { get; private set; }
    public Guid? NodeId { get; private set; }
    public Guid ReportedByUserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public ObstacleStatus Status { get; private set; } = ObstacleStatus.Active;
    public DateTimeOffset ReportedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    public Warehouse? Warehouse { get; private set; }
    public NavEdge? Edge { get; private set; }
    public NavNode? Node { get; private set; }
    public AppUser? ReportedByUser { get; private set; }

    private Obstacle() { }

    public Obstacle(Guid id, Guid warehouseId, Guid? edgeId, Guid? nodeId, Guid reportedByUserId, string reason)
    {
        if (edgeId is null && nodeId is null)
            throw new ArgumentException("EdgeId atau NodeId harus diisi minimal salah satu.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason wajib diisi.", nameof(reason));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        WarehouseId = warehouseId;
        EdgeId = edgeId;
        NodeId = nodeId;
        ReportedByUserId = reportedByUserId;
        Reason = reason.Trim();
        Status = ObstacleStatus.Active;
        ReportedAt = DateTimeOffset.UtcNow;
    }

    public void Resolve()
    {
        Status = ObstacleStatus.Resolved;
        ResolvedAt = DateTimeOffset.UtcNow;
    }
}