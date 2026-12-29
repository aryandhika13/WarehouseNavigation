namespace WarehouseNav.Domain.Entities;

public class Warehouse
{
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public double WidthMeters { get; private set; }
    public double HeightMeters { get; private set; }
    public double GridSizeMeters { get; private set; } = 1.0;
    public int LayoutVersion { get; private set; } = 1;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<Zone> Zones { get; private set; } = [];
    public ICollection<NavNode> NavNodes { get; private set; } = [];
    public ICollection<NavEdge> NavEdges { get; private set; } = [];
    public ICollection<Rack> Racks { get; private set; } = [];
    public ICollection<Obstacle> Obstacles { get; private set; } = [];

    private Warehouse() { }

    public Warehouse(Guid id, string code, string name, double widthMeters, double heightMeters, double gridSizeMeters = 1.0)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Code wajib diisi.", nameof(code));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name wajib diisi.", nameof(name));
        if (widthMeters <= 0) throw new ArgumentOutOfRangeException(nameof(widthMeters));
        if (heightMeters <= 0) throw new ArgumentOutOfRangeException(nameof(heightMeters));
        if (gridSizeMeters <= 0) throw new ArgumentOutOfRangeException(nameof(gridSizeMeters));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        WidthMeters = widthMeters;
        HeightMeters = heightMeters;
        GridSizeMeters = gridSizeMeters;
        LayoutVersion = 1;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void IncrementLayoutVersion()
    {
        LayoutVersion++;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}