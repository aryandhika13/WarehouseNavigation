namespace WarehouseNav.Domain.Entities;

public class SkuItem
{
    public Guid Id { get; private set; }
    public string SkuCode { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Category { get; private set; }
    public string Unit { get; private set; } = "PCS";
    public double WeightKg { get; private set; }

    public ICollection<BinInventory> BinInventories { get; private set; } = [];

    private SkuItem() { }

    public SkuItem(Guid id, string skuCode, string name, string? category, string unit = "PCS", double weightKg = 0)
    {
        if (string.IsNullOrWhiteSpace(skuCode)) throw new ArgumentException("SkuCode wajib diisi.", nameof(skuCode));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name wajib diisi.", nameof(name));
        if (weightKg < 0) throw new ArgumentOutOfRangeException(nameof(weightKg));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        SkuCode = skuCode.Trim().ToUpperInvariant();
        Name = name.Trim();
        Category = category?.Trim();
        Unit = string.IsNullOrWhiteSpace(unit) ? "PCS" : unit.Trim().ToUpperInvariant();
        WeightKg = weightKg;
    }
}