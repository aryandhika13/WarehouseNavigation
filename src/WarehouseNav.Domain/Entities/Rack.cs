namespace WarehouseNav.Domain.Entities;

public class Rack
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ZoneId { get; private set; }
    public Guid AccessNodeId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public double PosX { get; private set; }
    public double PosY { get; private set; }
    public double WidthMeters { get; private set; }
    public double HeightMeters { get; private set; }
    public double RotationDeg { get; private set; }
    public int BayCount { get; private set; }
    public int LevelCount { get; private set; }

    public Warehouse? Warehouse { get; private set; }
    public Zone? Zone { get; private set; }
    public NavNode? AccessNode { get; private set; }
    public ICollection<StorageBin> StorageBins { get; private set; } = [];

    private Rack() { }

    public Rack(
        Guid id,
        Guid warehouseId,
        Guid zoneId,
        Guid accessNodeId,
        string code,
        double posX,
        double posY,
        double widthMeters,
        double heightMeters,
        double rotationDeg = 0,
        int bayCount = 4,
        int levelCount = 3)
    {
        if (accessNodeId == Guid.Empty) throw new ArgumentException("AccessNodeId wajib diisi.", nameof(accessNodeId));
        if (widthMeters <= 0) throw new ArgumentOutOfRangeException(nameof(widthMeters));
        if (heightMeters <= 0) throw new ArgumentOutOfRangeException(nameof(heightMeters));
        if (bayCount <= 0) throw new ArgumentOutOfRangeException(nameof(bayCount));
        if (levelCount <= 0) throw new ArgumentOutOfRangeException(nameof(levelCount));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        WarehouseId = warehouseId;
        ZoneId = zoneId;
        AccessNodeId = accessNodeId;
        Code = code.Trim().ToUpperInvariant();
        PosX = posX;
        PosY = posY;
        WidthMeters = widthMeters;
        HeightMeters = heightMeters;
        RotationDeg = rotationDeg;
        BayCount = bayCount;
        LevelCount = levelCount;
    }
}