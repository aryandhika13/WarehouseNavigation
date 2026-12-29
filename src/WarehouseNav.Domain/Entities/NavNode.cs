using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Domain.Entities;

public class NavNode
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public double PosX { get; private set; }
    public double PosY { get; private set; }
    public NodeType NodeType { get; private set; }
    public string? Label { get; private set; }
    public string? QrCode { get; private set; }
    public bool IsWalkable { get; private set; } = true;
    public void SetWalkable(bool isWalkable) => IsWalkable = isWalkable;

    public Warehouse? Warehouse { get; private set; }

    public Coordinate2D Coordinate => new(PosX, PosY);

    private NavNode() { }

    public NavNode(Guid id, Guid warehouseId, Coordinate2D position, NodeType nodeType, string? label = null, string? qrCode = null, bool isWalkable = true)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        WarehouseId = warehouseId;
        PosX = position.X;
        PosY = position.Y;
        NodeType = nodeType;
        Label = label?.Trim();
        QrCode = string.IsNullOrWhiteSpace(qrCode) ? null : qrCode.Trim().ToUpperInvariant();
        IsWalkable = isWalkable;
    }
}