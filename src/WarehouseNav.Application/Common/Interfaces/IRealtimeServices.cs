using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Application.Common.Interfaces;

public interface IOperatorLiveStateStore
{
    Task SavePositionAsync(OperatorPositionDto position, CancellationToken ct = default);
    Task<IReadOnlyList<OperatorPositionDto>> GetActiveOperatorsAsync(Guid warehouseId, CancellationToken ct = default);
    Task RemoveOperatorAsync(Guid warehouseId, Guid userId, CancellationToken ct = default);
}

public interface IWarehouseRealtimeNotifier
{
    Task NotifyObstacleUpdatedAsync(ObstacleEventDto obstacleEvent, CancellationToken ct = default);
}