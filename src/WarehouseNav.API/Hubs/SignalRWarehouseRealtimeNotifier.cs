using Microsoft.AspNetCore.SignalR;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Hubs;

public sealed class SignalRWarehouseRealtimeNotifier(IHubContext<WarehouseHub> hubContext)
    : IWarehouseRealtimeNotifier
{
    public Task NotifyObstacleUpdatedAsync(ObstacleEventDto obstacleEvent, CancellationToken ct = default) =>
        hubContext.Clients
            .Group(WarehouseHub.GroupName(obstacleEvent.WarehouseId))
            .SendAsync("ObstacleUpdated", obstacleEvent, ct);
}