using WarehouseNav.Application.Common.Models;

namespace WarehouseNav.Application.Common.Interfaces;

public interface IWarehouseGraphCache
{
    Task<WarehouseGraphSnapshot> GetGraphAsync(Guid warehouseId, CancellationToken ct = default);
    Task ReloadWarehouseGraphAsync(Guid warehouseId, bool publishToRedis = true, CancellationToken ct = default);
    Task SetEdgeBlockedAsync(Guid warehouseId, Guid edgeId, bool isBlocked, bool publishToRedis = true, CancellationToken ct = default);
    Task SetNodeWalkableAsync(Guid warehouseId, Guid nodeId, bool isWalkable, bool publishToRedis = true, CancellationToken ct = default);
}