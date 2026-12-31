using WarehouseNav.Domain.Entities;
using WarehouseNav.Domain.Exceptions;
using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Domain.Tests;

public class StorageBinCapacityTests
{
    private static StorageBin CreateBin(int maxCapacity = 50, int thresholdPercent = 20) =>
        new(Guid.NewGuid(), Guid.NewGuid(), LocationCode.Create("A02", 1, 1), isActive: true, baySpan: 1, levelSpan: 1, maxCapacity: maxCapacity, lowCapacityThresholdPercent: thresholdPercent);

    [Fact]
    public void AdjustStock_WithinCapacity_SucceedsAndUpdatesUsedRemaining()
    {
        var bin = CreateBin(maxCapacity: 50);
        var sku1 = Guid.NewGuid();

        var item = bin.AdjustStock(sku1, 30);

        Assert.NotNull(item);
        Assert.Equal(30, item!.Quantity);
        Assert.Equal(30, bin.UsedCapacity);
        Assert.Equal(20, bin.RemainingCapacity);
        Assert.Equal(BinCapacityStatus.Available, bin.CapacityStatus);
        Assert.Null(bin.GetCapacityMessage());
    }

    [Fact]
    public void AdjustStock_ExceedingMaxCapacity_SingleAndMultiSku_ThrowsBinCapacityExceededException()
    {
        var bin = CreateBin(maxCapacity: 50);
        var sku1 = Guid.NewGuid();
        var sku2 = Guid.NewGuid();

        bin.AdjustStock(sku1, 35);

        // Single SKU melebihi kapasitas
        var exSingle = Assert.Throws<BinCapacityExceededException>(() => bin.AdjustStock(sku1, 20));
        Assert.Equal("A02-B01-L1", exSingle.LocationCode);
        Assert.Equal(50, exSingle.MaxCapacity);
        Assert.Equal(35, exSingle.UsedCapacity);
        Assert.Equal(15, exSingle.RemainingCapacity);
        Assert.Equal(20, exSingle.RequestedDelta);

        // Campuran Multi-SKU melebihi kapasitas
        bin.AdjustStock(sku2, 10); // total 45/50
        var exMulti = Assert.Throws<BinCapacityExceededException>(() => bin.AdjustStock(sku2, 6));
        Assert.Equal(45, exMulti.UsedCapacity);
        Assert.Equal(5, exMulti.RemainingCapacity);
    }

    [Fact]
    public void CapacityStatus_Transitions_AvailableToLowCapacityToFull_WithExpectedMessages()
    {
        var bin = CreateBin(maxCapacity: 50, thresholdPercent: 20);
        var sku = Guid.NewGuid();

        // 30/50 -> sisa 20 (40%) -> Available
        bin.AdjustStock(sku, 30);
        Assert.Equal(BinCapacityStatus.Available, bin.CapacityStatus);
        Assert.Null(bin.GetCapacityMessage());

        // 45/50 -> sisa 5 (10% <= 20%) -> LowCapacity
        bin.AdjustStock(sku, 15);
        Assert.Equal(BinCapacityStatus.LowCapacity, bin.CapacityStatus);
        Assert.Contains("tersisa 5 dari 50 unit", bin.GetCapacityMessage());

        // 50/50 -> sisa 0 -> Full
        bin.AdjustStock(sku, 5);
        Assert.Equal(BinCapacityStatus.Full, bin.CapacityStatus);
        Assert.Contains("Bin penuh (50/50 unit)", bin.GetCapacityMessage());

        // Stock-out kembali ke Available
        bin.AdjustStock(sku, -25);
        Assert.Equal(BinCapacityStatus.Available, bin.CapacityStatus);
        Assert.Null(bin.GetCapacityMessage());
    }

    [Fact]
    public void UpdateCapacity_BelowUsedCapacity_ThrowsInvalidOperationException()
    {
        var bin = CreateBin(maxCapacity: 100);
        bin.AdjustStock(Guid.NewGuid(), 60);

        Assert.Throws<InvalidOperationException>(() => bin.UpdateCapacity(50));

        bin.UpdateCapacity(60, lowCapacityThresholdPercent: 25);
        Assert.Equal(60, bin.MaxCapacity);
        Assert.Equal(25, bin.LowCapacityThresholdPercent);
        Assert.Equal(BinCapacityStatus.Full, bin.CapacityStatus);
    }

    [Fact]
    public void AdjustStock_StockOutToZeroRemovesInventory_NegativeThrowsInvalidOperation()
    {
        var bin = CreateBin(maxCapacity: 50);
        var sku = Guid.NewGuid();

        bin.AdjustStock(sku, 10);
        Assert.Throws<InvalidOperationException>(() => bin.AdjustStock(sku, -11));

        var removed = bin.AdjustStock(sku, -10);
        Assert.Null(removed);
        Assert.Empty(bin.Inventories);
        Assert.Equal(0, bin.UsedCapacity);
    }
}

