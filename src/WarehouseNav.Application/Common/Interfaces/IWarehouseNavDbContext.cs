using Microsoft.EntityFrameworkCore;
using WarehouseNav.Domain.Entities;

namespace WarehouseNav.Application.Common.Interfaces;

public interface IWarehouseNavDbContext
{
    DbSet<Warehouse> Warehouses { get; }
    DbSet<Zone> Zones { get; }
    DbSet<NavNode> NavNodes { get; }
    DbSet<NavEdge> NavEdges { get; }
    DbSet<Rack> Racks { get; }
    DbSet<StorageBin> StorageBins { get; }
    DbSet<SkuItem> SkuItems { get; }
    DbSet<BinInventory> BinInventories { get; }
    DbSet<Obstacle> Obstacles { get; }
    DbSet<AppUser> AppUsers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInBinLockTransactionAsync<TResult>(
        Guid storageBinId,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);
}