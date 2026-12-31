using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Domain.Entities;

namespace WarehouseNav.Infrastructure.Persistence;

public class WarehouseNavDbContext(DbContextOptions<WarehouseNavDbContext> options)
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("WareHouse");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WarehouseNavDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    public async Task<TResult> ExecuteInBinLockTransactionAsync<TResult>(
        Guid storageBinId,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
            return await action(cancellationToken);

        await using var tx = await Database.BeginTransactionAsync(cancellationToken);

        if (Database.IsNpgsql())
        {
            await Database.ExecuteSqlRawAsync(
                """SELECT id FROM "WareHouse".storage_bins WHERE id = {0} FOR UPDATE""",
                [storageBinId],
                cancellationToken);
        }

        var result = await action(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return result;
    }
}