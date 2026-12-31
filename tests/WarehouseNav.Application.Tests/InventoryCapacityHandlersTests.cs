using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Application.Features.Inventory;
using WarehouseNav.Domain.Entities;
using WarehouseNav.Domain.Exceptions;
using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Tests;

public class InventoryCapacityHandlersTests
{
    private sealed class TestWarehouseDbContext(DbContextOptions<TestWarehouseDbContext> options)
        : DbContext(options), IWarehouseNavDbContext
    {
        public DbSet<Warehouse> Warehouses => Set<Warehouse>();
        public DbSet<Zone> Zones => Set<Zone>();
        public DbSet<NavNode> NavNodes => Set<NavNode>();
        public DbSet<NavEdge> NavEdges => Set<NavEdge>();
        public DbSet<Rack> Racks => Set<Rack>();
        public DbSet<StorageBin> StorageBins => Set<StorageBin>();
        public DbSet<SkuItem> SkuItems => Set<SkuItem>();
        public DbSet<BinInventory> BinInventories => Set<BinInventory>();
        public DbSet<Obstacle> Obstacles => Set<Obstacle>();
        public DbSet<AppUser> AppUsers => Set<AppUser>();

        public Task<TResult> ExecuteInBinLockTransactionAsync<TResult>(
            Guid storageBinId,
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default) => action(cancellationToken);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<NavNode>().Ignore(n => n.Coordinate);
            modelBuilder.Entity<StorageBin>().Ignore(b => b.EndBayNumber);
            modelBuilder.Entity<StorageBin>().Ignore(b => b.EndLevelNumber);
            modelBuilder.Entity<StorageBin>().Ignore(b => b.UsedCapacity);
            modelBuilder.Entity<StorageBin>().Ignore(b => b.RemainingCapacity);
            modelBuilder.Entity<StorageBin>().Ignore(b => b.CapacityStatus);
        }
    }

    private static TestWarehouseDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<TestWarehouseDbContext>()
            .UseInMemoryDatabase($"wh-cap-{Guid.NewGuid():N}")
            .Options;
        return new TestWarehouseDbContext(opts);
    }

    [Fact]
    public async Task AdjustBinStockCommandHandler_ValidStockIn_ReturnsLowCapacityAndFullStatus()
    {
        await using var db = CreateDb();
        var wh = new Warehouse(Guid.NewGuid(), "WH-T1", "Gudang Uji", 40, 24, 1);
        var zone = new Zone(Guid.NewGuid(), wh.Id, "ZA", "Zona A", "#10b981", 0, 0, 20, 20);
        var node = new NavNode(Guid.NewGuid(), wh.Id, new Coordinate2D(4, 4), NodeType.RackAccess, "Akses");
        var rack = new Rack(Guid.NewGuid(), wh.Id, zone.Id, node.Id, "A01", 6, 4, 2.5, 4.0, 0, 3, 3);
        var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create("A01", 1, 1), true, 1, 1, maxCapacity: 50, lowCapacityThresholdPercent: 20);
        var sku1 = new SkuItem(Guid.NewGuid(), "SKU-001", "Baut M10", "Hardware", "BOX", 2.0);
        var sku2 = new SkuItem(Guid.NewGuid(), "SKU-002", "Mur M10", "Hardware", "BOX", 1.5);

        db.Warehouses.Add(wh);
        db.Zones.Add(zone);
        db.NavNodes.Add(node);
        db.Racks.Add(rack);
        db.StorageBins.Add(bin);
        db.SkuItems.AddRange(sku1, sku2);
        await db.SaveChangesAsync();

        var handler = new AdjustBinStockCommandHandler(db);

        // Stock-in 42 unit -> tersisa 8 (16% <= 20%) -> LowCapacity
        var resLow = await handler.Handle(new AdjustBinStockCommand(bin.Id, sku1.Id, 42), CancellationToken.None);
        Assert.Equal(50, resLow.MaxCapacity);
        Assert.Equal(42, resLow.UsedCapacity);
        Assert.Equal(8, resLow.RemainingCapacity);
        Assert.Equal(BinCapacityStatus.LowCapacity, resLow.Status);
        Assert.Contains("tersisa 8 dari 50 unit", resLow.CapacityMessage);

        // Stock-in SKU kedua 8 unit -> 50/50 -> Full
        var resFull = await handler.Handle(new AdjustBinStockCommand(bin.Id, sku2.Id, 8), CancellationToken.None);
        Assert.Equal(50, resFull.UsedCapacity);
        Assert.Equal(0, resFull.RemainingCapacity);
        Assert.Equal(BinCapacityStatus.Full, resFull.Status);
        Assert.Contains("Bin penuh (50/50 unit)", resFull.CapacityMessage);

        // Stock-in melebihi kapasitas -> BinCapacityExceededException
        await Assert.ThrowsAsync<BinCapacityExceededException>(() =>
            handler.Handle(new AdjustBinStockCommand(bin.Id, sku1.Id, 1), CancellationToken.None));
    }

    [Fact]
    public async Task SearchInventoryQueryHandler_ComputesUsedCapacityAcrossAllSkusInBin()
    {
        await using var db = CreateDb();
        var wh = new Warehouse(Guid.NewGuid(), "WH-T2", "Gudang Uji 2", 40, 24, 1);
        var zone = new Zone(Guid.NewGuid(), wh.Id, "ZA", "Zona A", "#10b981", 0, 0, 20, 20);
        var node = new NavNode(Guid.NewGuid(), wh.Id, new Coordinate2D(4, 4), NodeType.RackAccess, "Akses");
        var rack = new Rack(Guid.NewGuid(), wh.Id, zone.Id, node.Id, "A02", 6, 4, 2.5, 4.0, 0, 3, 3);
        var bin = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create("A02", 1, 1), true, 1, 1, maxCapacity: 50, lowCapacityThresholdPercent: 20);
        var skuA = new SkuItem(Guid.NewGuid(), "SKU-ALPHA", "Alpha Part", "Part", "PCS", 1.0);
        var skuB = new SkuItem(Guid.NewGuid(), "SKU-BETA", "Beta Part", "Part", "PCS", 1.0);

        db.Warehouses.Add(wh);
        db.Zones.Add(zone);
        db.NavNodes.Add(node);
        db.Racks.Add(rack);
        db.StorageBins.Add(bin);
        db.SkuItems.AddRange(skuA, skuB);
        db.BinInventories.AddRange(
            new BinInventory(Guid.NewGuid(), bin.Id, skuA.Id, 15),
            new BinInventory(Guid.NewGuid(), bin.Id, skuB.Id, 30)); // total 45/50 -> LowCapacity
        await db.SaveChangesAsync();

        var handler = new SearchInventoryQueryHandler(db);
        var results = await handler.Handle(new SearchInventoryQuery(wh.Id, "ALPHA"), CancellationToken.None);

        var hit = Assert.Single(results);
        Assert.Equal("SKU-ALPHA", hit.SkuCode);
        Assert.Equal(15, hit.Quantity);          // stok SKU-ALPHA sendiri
        Assert.Equal(50, hit.MaxCapacity);
        Assert.Equal(45, hit.UsedCapacity);      // total gabungan SKU-ALPHA (15) + SKU-BETA (30)
        Assert.Equal(5, hit.RemainingCapacity);
        Assert.Equal(BinCapacityStatus.LowCapacity, hit.CapacityStatus);
        Assert.Contains("tersisa 5 dari 50 unit", hit.CapacityMessage);
    }
}
