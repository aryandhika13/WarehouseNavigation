namespace WarehouseNav.Domain.Entities;

public class BinInventory
{
    public Guid Id { get; private set; }
    public Guid StorageBinId { get; private set; }
    public Guid SkuItemId { get; private set; }
    public int Quantity { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public StorageBin? StorageBin { get; private set; }
    public SkuItem? SkuItem { get; private set; }

    private BinInventory() { }

    public BinInventory(Guid id, Guid storageBinId, Guid skuItemId, int quantity)
    {
        if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        StorageBinId = storageBinId;
        SkuItemId = skuItemId;
        Quantity = quantity;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdateQuantity(int newQuantity)
    {
        if (newQuantity < 0) throw new ArgumentOutOfRangeException(nameof(newQuantity));
        Quantity = newQuantity;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}