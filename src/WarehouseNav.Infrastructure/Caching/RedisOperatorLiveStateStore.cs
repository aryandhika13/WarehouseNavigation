using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Infrastructure.Caching;

public sealed class RedisOperatorLiveStateStore(
    ILogger<RedisOperatorLiveStateStore> logger,
    IConnectionMultiplexer? redis = null) : IOperatorLiveStateStore
{
    private static readonly TimeSpan PositionTtl = TimeSpan.FromSeconds(60);

    // Fallback in-memory saat Redis lokal belum dinyalakan
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, OperatorPositionDto>> _memoryStore = new();

    public async Task SavePositionAsync(OperatorPositionDto position, CancellationToken ct = default)
    {
        var whMap = _memoryStore.GetOrAdd(position.WarehouseId, _ => new ConcurrentDictionary<Guid, OperatorPositionDto>());
        whMap[position.UserId] = position;

        if (redis is not { IsConnected: true })
            return;

        try
        {
            var db = redis.GetDatabase();
            var operatorKey = OperatorKey(position.WarehouseId, position.UserId);
            var setKey = WarehouseOperatorsKey(position.WarehouseId);
            var json = JsonSerializer.Serialize(position);

            await db.StringSetAsync(operatorKey, json, PositionTtl);
            await db.SetAddAsync(setKey, position.UserId.ToString());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gagal menyimpan posisi operator ke Redis, menggunakan fallback memori lokal.");
        }
    }

    public async Task<IReadOnlyList<OperatorPositionDto>> GetActiveOperatorsAsync(Guid warehouseId, CancellationToken ct = default)
    {
        if (redis is { IsConnected: true })
        {
            try
            {
                var db = redis.GetDatabase();
                var setKey = WarehouseOperatorsKey(warehouseId);
                var members = await db.SetMembersAsync(setKey);
                var results = new List<OperatorPositionDto>();

                foreach (var member in members)
                {
                    if (!Guid.TryParse(member.ToString(), out var userId))
                        continue;

                    var raw = await db.StringGetAsync(OperatorKey(warehouseId, userId));
                    if (raw.IsNullOrEmpty)
                    {
                        // TTL sudah habis -> bersihkan dari set aktif
                        await db.SetRemoveAsync(setKey, member);
                        continue;
                    }

                    var dto = JsonSerializer.Deserialize<OperatorPositionDto>(raw.ToString());
                    if (dto is not null)
                        results.Add(dto);
                }

                return results;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Gagal membaca daftar operator dari Redis, menggunakan fallback memori lokal.");
            }
        }

        // Fallback memori lokal dengan pembersihan TTL 60 detik
        if (!_memoryStore.TryGetValue(warehouseId, out var whMap))
            return [];

        var cutoff = DateTimeOffset.UtcNow - PositionTtl;
        var active = new List<OperatorPositionDto>();

        foreach (var (uid, pos) in whMap)
        {
            if (pos.UpdatedAt < cutoff)
                whMap.TryRemove(uid, out _);
            else
                active.Add(pos);
        }

        return active;
    }

    public async Task RemoveOperatorAsync(Guid warehouseId, Guid userId, CancellationToken ct = default)
    {
        if (_memoryStore.TryGetValue(warehouseId, out var whMap))
            whMap.TryRemove(userId, out _);

        if (redis is not { IsConnected: true })
            return;

        try
        {
            var db = redis.GetDatabase();
            await db.KeyDeleteAsync(OperatorKey(warehouseId, userId));
            await db.SetRemoveAsync(WarehouseOperatorsKey(warehouseId), userId.ToString());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gagal menghapus posisi operator dari Redis.");
        }
    }

    private static string OperatorKey(Guid warehouseId, Guid userId) => $"wh:{warehouseId}:operator:{userId}";
    private static string WarehouseOperatorsKey(Guid warehouseId) => $"wh:{warehouseId}:operators";
}