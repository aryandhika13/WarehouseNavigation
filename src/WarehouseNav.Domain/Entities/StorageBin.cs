using WarehouseNav.Domain.ValueObjects;

namespace WarehouseNav.Domain.Entities;

public class StorageBin
{
    public Guid Id { get; private set; }
    public Guid RackId { get; private set; }
    public string LocationCode { get; private set; } = string.Empty;
    public int BayNumber { get; private set; }
    public int LevelNumber { get; private set; }
    public bool IsActive { get; private set; } = true;

    public Rack? Rack { get; private set; }
    public ICollection<BinInventory> Inventories { get; private set; } = [];

    private StorageBin() { }

    public StorageBin(Guid id, Guid rackId, LocationCode locationCode, bool isActive = true)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        RackId = rackId;
        LocationCode = locationCode.Value;
        BayNumber = locationCode.BayNumber;
        LevelNumber = locationCode.LevelNumber;
        IsActive = isActive;
    }
}