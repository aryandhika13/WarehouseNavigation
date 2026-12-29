namespace WarehouseNav.Domain.Entities;

public class Zone
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string ColorHex { get; private set; } = "#10b981";
    public double PosX { get; private set; }
    public double PosY { get; private set; }
    public double WidthMeters { get; private set; }
    public double HeightMeters { get; private set; }

    public Warehouse? Warehouse { get; private set; }
    public ICollection<Rack> Racks { get; private set; } = [];

    private Zone() { }

    public Zone(Guid id, Guid warehouseId, string code, string name, string colorHex, double posX, double posY, double widthMeters, double heightMeters)
    {
        if (widthMeters <= 0) throw new ArgumentOutOfRangeException(nameof(widthMeters));
        if (heightMeters <= 0) throw new ArgumentOutOfRangeException(nameof(heightMeters));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        WarehouseId = warehouseId;
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#10b981" : colorHex.Trim();
        PosX = posX;
        PosY = posY;
        WidthMeters = widthMeters;
        HeightMeters = heightMeters;
    }
}