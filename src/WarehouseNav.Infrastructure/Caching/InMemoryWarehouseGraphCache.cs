using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Application.Common.Models;
using WarehouseNav.Infrastructure.Persistence;

namespace WarehouseNav.Infrastructure.Caching;

public sealed record GraphInvalidateMessage(Guid InstanceId, Guid WarehouseId);
public sealed record ObstacleSyncMessage(Guid InstanceId, Guid WarehouseId, Guid? EdgeId, Guid? NodeId, bool IsBlocked);

public sealed class InMemoryWarehouseGraphCache : IWarehouseGraphCache
{
    public static readonly RedisChannel GraphInvalidateChannel = RedisChannel.Literal("ch:wh:graph_invalidate");
    public static readonly RedisChannel ObstacleChangedChannel = RedisChannel.Literal("ch:wh:obstacle_changed");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<InMemoryWarehouseGraphCache> _logger;
    private readonly ConcurrentDictionary<Guid, WarehouseGraphSnapshot> _snapshots = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _loadLocks = new();
    private readonly Guid _instanceId = Guid.NewGuid();

    public InMemoryWarehouseGraphCache(
        IServiceScopeFactory scopeFactory,
        ILogger<InMemoryWarehouseGraphCache> logger,
        IConnectionMultiplexer? redis = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _redis = redis;

        SubscribeToRedis();
    }

    public async Task<WarehouseGraphSnapshot> GetGraphAsync(Guid warehouseId, CancellationToken ct = default)
    {
        if (_snapshots.TryGetValue(warehouseId, out var cached))
            return cached;

        await ReloadWarehouseGraphAsync(warehouseId, publishToRedis: false, ct);
        return _snapshots[warehouseId];
    }

    public async Task ReloadWarehouseGraphAsync(Guid warehouseId, bool publishToRedis = true, CancellationToken ct = default)
    {
        var gate = _loadLocks.GetOrAdd(warehouseId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<WarehouseNavDbContext>();

            var nodes = await db.NavNodes
                .AsNoTracking()
                .Where(n => n.WarehouseId == warehouseId)
                .Select(n => new GraphNode(n.Id, n.PosX, n.PosY, n.NodeType, n.Label, n.QrCode, n.IsWalkable))
                .ToListAsync(ct);

            var edges = await db.NavEdges
                .AsNoTracking()
                .Where(e => e.WarehouseId == warehouseId)
                .Select(e => new GraphEdge(e.Id, e.FromNodeId, e.ToNodeId, e.DistanceMeters, e.IsOneWay, e.MaxWidthMeters, e.CongestionWeight, e.AisleName, e.IsBlocked))
                .ToListAsync(ct);

            var snapshot = new WarehouseGraphSnapshot(warehouseId, nodes, edges);
            _snapshots[warehouseId] = snapshot;

            if (publishToRedis)
                await PublishGraphInvalidateAsync(warehouseId);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SetEdgeBlockedAsync(Guid warehouseId, Guid edgeId, bool isBlocked, bool publishToRedis = true, CancellationToken ct = default)
    {
        if (_snapshots.TryGetValue(warehouseId, out var current))
            _snapshots[warehouseId] = current.WithEdgeBlocked(edgeId, isBlocked);

        if (publishToRedis && _redis is { IsConnected: true })
        {
            try
            {
                var db = _redis.GetDatabase();
                var key = $"wh:{warehouseId}:blocked_edges";
                if (isBlocked)
                    await db.SetAddAsync(key, edgeId.ToString());
                else
                    await db.SetRemoveAsync(key, edgeId.ToString());

                var payload = JsonSerializer.Serialize(new ObstacleSyncMessage(_instanceId, warehouseId, edgeId, null, isBlocked));
                await _redis.GetSubscriber().PublishAsync(ObstacleChangedChannel, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal sinkronisasi status blocked edge ke Redis.");
            }
        }
    }

    public async Task SetNodeWalkableAsync(Guid warehouseId, Guid nodeId, bool isWalkable, bool publishToRedis = true, CancellationToken ct = default)
    {
        if (_snapshots.TryGetValue(warehouseId, out var current))
            _snapshots[warehouseId] = current.WithNodeWalkable(nodeId, isWalkable);

        if (publishToRedis && _redis is { IsConnected: true })
        {
            try
            {
                var payload = JsonSerializer.Serialize(new ObstacleSyncMessage(_instanceId, warehouseId, null, nodeId, !isWalkable));
                await _redis.GetSubscriber().PublishAsync(ObstacleChangedChannel, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal sinkronisasi status walkable node ke Redis.");
            }
        }
    }

    private async Task PublishGraphInvalidateAsync(Guid warehouseId)
    {
        if (_redis is not { IsConnected: true })
            return;

        try
        {
            var payload = JsonSerializer.Serialize(new GraphInvalidateMessage(_instanceId, warehouseId));
            await _redis.GetSubscriber().PublishAsync(GraphInvalidateChannel, payload);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gagal publish graph_invalidate ke Redis.");
        }
    }

    private void SubscribeToRedis()
    {
        if (_redis is null)
            return;

        try
        {
            var sub = _redis.GetSubscriber();

            sub.Subscribe(GraphInvalidateChannel, (channel, value) =>
            {
                if (value.IsNullOrEmpty) return;
                var msg = JsonSerializer.Deserialize<GraphInvalidateMessage>(value.ToString());
                if (msg is null || msg.InstanceId == _instanceId) return;

                _ = Task.Run(() => ReloadWarehouseGraphAsync(msg.WarehouseId, publishToRedis: false));
            });

            sub.Subscribe(ObstacleChangedChannel, (channel, value) =>
            {
                if (value.IsNullOrEmpty) return;
                var msg = JsonSerializer.Deserialize<ObstacleSyncMessage>(value.ToString());
                if (msg is null || msg.InstanceId == _instanceId) return;

                if (msg.EdgeId.HasValue)
                    _ = Task.Run(() => SetEdgeBlockedAsync(msg.WarehouseId, msg.EdgeId.Value, msg.IsBlocked, publishToRedis: false));

                if (msg.NodeId.HasValue)
                    _ = Task.Run(() => SetNodeWalkableAsync(msg.WarehouseId, msg.NodeId.Value, !msg.IsBlocked, publishToRedis: false));
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis Pub/Sub subscriber tidak aktif (Redis belum terhubung).");
        }
    }
}