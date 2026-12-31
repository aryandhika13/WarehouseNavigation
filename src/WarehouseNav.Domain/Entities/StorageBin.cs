using WarehouseNav.Domain.Exceptions;
using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Domain.Entities;

public class StorageBin
{
    public Guid Id { get; private set; }
    public Guid RackId { get; private set; }
    public string LocationCode { get; private set; } = string.Empty;
    public int BayNumber { get; private set; }
    public int LevelNumber { get; private set; }
    public int BaySpan { get; private set; } = 1;
    public int LevelSpan { get; private set; } = 1;
    public int MaxCapacity { get; private set; } = 100;
    public int LowCapacityThresholdPercent { get; private set; } = 20;
    public bool IsActive { get; private set; } = true;

    public int EndBayNumber => BayNumber + BaySpan - 1;
    public int EndLevelNumber => LevelNumber + LevelSpan - 1;
    public int UsedCapacity => Inventories.Sum(i => i.Quantity);
    public int RemainingCapacity => Math.Max(0, MaxCapacity - UsedCapacity);

    public BinCapacityStatus CapacityStatus
    {
        get
        {
            if (RemainingCapacity == 0)
                return BinCapacityStatus.Full;

            return (RemainingCapacity * 100.0 / MaxCapacity) <= LowCapacityThresholdPercent
                ? BinCapacityStatus.LowCapacity
                : BinCapacityStatus.Available;
        }
    }

    public Rack? Rack { get; private set; }
    public ICollection<BinInventory> Inventories { get; private set; } = [];

    private StorageBin() { }

    public StorageBin(
        Guid id,
        Guid rackId,
        LocationCode locationCode,
        bool isActive = true,
        int baySpan = 1,
        int levelSpan = 1,
        int maxCapacity = 100,
        int lowCapacityThresholdPercent = 20)
    {
        if (baySpan <= 0)
            throw new ArgumentOutOfRangeException(nameof(baySpan), "BaySpan harus lebih besar dari 0.");
        if (levelSpan <= 0)
            throw new ArgumentOutOfRangeException(nameof(levelSpan), "LevelSpan harus lebih besar dari 0.");
        if (maxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxCapacity), "MaxCapacity harus lebih besar dari 0.");
        if (lowCapacityThresholdPercent is < 1 or > 99)
            throw new ArgumentOutOfRangeException(nameof(lowCapacityThresholdPercent), "LowCapacityThresholdPercent harus antara 1 dan 99.");

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        RackId = rackId;
        LocationCode = locationCode.Value;
        BayNumber = locationCode.BayNumber;
        LevelNumber = locationCode.LevelNumber;
        BaySpan = baySpan;
        LevelSpan = levelSpan;
        MaxCapacity = maxCapacity;
        LowCapacityThresholdPercent = lowCapacityThresholdPercent;
        IsActive = isActive;
    }

    public bool FitsWithin(Rack rack)
    {
        ArgumentNullException.ThrowIfNull(rack);
        return BayNumber >= 1
            && LevelNumber >= 1
            && EndBayNumber <= rack.BayCount
            && EndLevelNumber <= rack.LevelCount;
    }

    public bool OverlapsWith(StorageBin other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (RackId != other.RackId)
            return false;

        var bayOverlap = BayNumber <= other.EndBayNumber && other.BayNumber <= EndBayNumber;
        var levelOverlap = LevelNumber <= other.EndLevelNumber && other.LevelNumber <= EndLevelNumber;
        return bayOverlap && levelOverlap;
    }

    public void UpdateCapacity(int maxCapacity, int lowCapacityThresholdPercent = 20)
    {
        if (maxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxCapacity), "MaxCapacity harus lebih besar dari 0.");
        if (lowCapacityThresholdPercent is < 1 or > 99)
            throw new ArgumentOutOfRangeException(nameof(lowCapacityThresholdPercent), "LowCapacityThresholdPercent harus antara 1 dan 99.");
        if (maxCapacity < UsedCapacity)
            throw new InvalidOperationException(
                $"MaxCapacity ({maxCapacity}) tidak boleh lebih kecil dari kapasitas yang sedang terpakai ({UsedCapacity} unit) pada bin '{LocationCode}'.");

        MaxCapacity = maxCapacity;
        LowCapacityThresholdPercent = lowCapacityThresholdPercent;
    }

    public bool CanAccommodate(int additionalUnits) =>
        additionalUnits >= 0 && (UsedCapacity + additionalUnits) <= MaxCapacity;

    public BinInventory? AdjustStock(Guid skuItemId, int quantityDelta)
    {
        if (skuItemId == Guid.Empty)
            throw new ArgumentException("SkuItemId wajib diisi.", nameof(skuItemId));

        var existing = Inventories.FirstOrDefault(i => i.SkuItemId == skuItemId);
        if (quantityDelta == 0)
            return existing;

        if (quantityDelta > 0 && !CanAccommodate(quantityDelta))
            throw new BinCapacityExceededException(LocationCode, MaxCapacity, UsedCapacity, quantityDelta);

        if (existing is null)
        {
            if (quantityDelta < 0)
                throw new InvalidOperationException(
                    $"SKU tidak ditemukan pada bin '{LocationCode}' sehingga stok tidak dapat dikurangi.");

            var created = new BinInventory(Guid.NewGuid(), Id, skuItemId, quantityDelta);
            Inventories.Add(created);
            return created;
        }

        var nextQty = existing.Quantity + quantityDelta;
        if (nextQty < 0)
            throw new InvalidOperationException(
                $"Stok SKU pada bin '{LocationCode}' tidak mencukupi (tersedia {existing.Quantity}, diminta {quantityDelta}).");

        if (nextQty == 0)
        {
            Inventories.Remove(existing);
            return null;
        }

        existing.UpdateQuantity(nextQty);
        return existing;
    }

    public string? GetCapacityMessage() => CapacityStatus switch
    {
        BinCapacityStatus.Full => $"Bin penuh ({UsedCapacity}/{MaxCapacity} unit)",
        BinCapacityStatus.LowCapacity => $"Kapasitas hampir penuh: tersisa {RemainingCapacity} dari {MaxCapacity} unit",
        _ => null
    };

    public string FormatDisplayLocation()
    {
        if (BaySpan == 1 && LevelSpan == 1)
            return LocationCode;

        var dashIndex = LocationCode.IndexOf('-');
        var rackCode = dashIndex > 0 ? LocationCode[..dashIndex] : LocationCode;
        var bayPart = BaySpan > 1 ? $"B{BayNumber:D2}..B{EndBayNumber:D2}" : $"B{BayNumber:D2}";
        var levelPart = LevelSpan > 1 ? $"L{LevelNumber}..L{EndLevelNumber}" : $"L{LevelNumber}";
        return $"{rackCode}-{bayPart}-{levelPart}";
    }
}