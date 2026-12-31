namespace WarehouseNav.Domain.Exceptions;

public sealed class BinCapacityExceededException(
    string locationCode,
    int maxCapacity,
    int usedCapacity,
    int requestedDelta)
    : Exception($"Kapasitas bin '{locationCode}' tidak mencukupi. Terpakai {usedCapacity}/{maxCapacity} unit (tersisa {Math.Max(0, maxCapacity - usedCapacity)} unit), penambahan {requestedDelta} unit ditolak.")
{
    public string LocationCode { get; } = locationCode;
    public int MaxCapacity { get; } = maxCapacity;
    public int UsedCapacity { get; } = usedCapacity;
    public int RequestedDelta { get; } = requestedDelta;
    public int RemainingCapacity => Math.Max(0, MaxCapacity - UsedCapacity);
}

