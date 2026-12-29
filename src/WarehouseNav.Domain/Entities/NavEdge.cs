namespace WarehouseNav.Domain.Entities;

public class NavEdge
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid FromNodeId { get; private set; }
    public Guid ToNodeId { get; private set; }
    public double DistanceMeters { get; private set; }
    public bool IsOneWay { get; private set; }
    public double MaxWidthMeters { get; private set; } = 3.0;
    public double CongestionWeight { get; private set; } = 1.0;
    public string? AisleName { get; private set; }
    public bool IsBlocked { get; private set; }

    public Warehouse? Warehouse { get; private set; }
    public NavNode? FromNode { get; private set; }
    public NavNode? ToNode { get; private set; }

    private NavEdge() { }

    public NavEdge(
        Guid id,
        Guid warehouseId,
        Guid fromNodeId,
        Guid toNodeId,
        double distanceMeters,
        bool isOneWay = false,
        double maxWidthMeters = 3.0,
        double congestionWeight = 1.0,
        string? aisleName = null,
        bool isBlocked = false)
    {
        if (fromNodeId == toNodeId) throw new ArgumentException("FromNodeId dan ToNodeId tidak boleh sama.");
        if (distanceMeters <= 0) throw new ArgumentOutOfRangeException(nameof(distanceMeters));
        if (maxWidthMeters <= 0) throw new ArgumentOutOfRangeException(nameof(maxWidthMeters));
        if (congestionWeight < 1.0) throw new ArgumentOutOfRangeException(nameof(congestionWeight));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        WarehouseId = warehouseId;
        FromNodeId = fromNodeId;
        ToNodeId = toNodeId;
        DistanceMeters = distanceMeters;
        IsOneWay = isOneWay;
        MaxWidthMeters = maxWidthMeters;
        CongestionWeight = congestionWeight;
        AisleName = aisleName?.Trim();
        IsBlocked = isBlocked;
    }

    public void SetBlocked(bool isBlocked) => IsBlocked = isBlocked;
}