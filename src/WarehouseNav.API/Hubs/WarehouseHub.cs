using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Application.Routing;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Hubs;

[Authorize]
public sealed class WarehouseHub(
    IWarehouseGraphCache graphCache,
    IMapMatchingService mapMatcher,
    IOperatorLiveStateStore liveStateStore) : Hub
{
    public static string GroupName(Guid warehouseId) => $"wh:{warehouseId}";

    public async Task<IReadOnlyList<OperatorPositionDto>> JoinWarehouseGroup(Guid warehouseId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(warehouseId));
        return await liveStateStore.GetActiveOperatorsAsync(warehouseId, Context.ConnectionAborted);
    }

    public async Task LeaveWarehouseGroup(Guid warehouseId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(warehouseId));
    }

    public async Task<OperatorPositionDto?> UpdatePosition(UpdatePositionDto dto)
    {
        var userIdStr = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            throw new HubException("User tidak terautentikasi.");

        var username = Context.User?.FindFirstValue(ClaimTypes.Name) ?? "unknown";
        var fullName = Context.User?.FindFirstValue("full_name") ?? username;

        var graph = await graphCache.GetGraphAsync(dto.WarehouseId, Context.ConnectionAborted);

        double finalX;
        double finalY;
        Guid? nearestEdgeId = null;
        Guid? nearestNodeId = null;

        // 1. Jika hasil scan QR checkpoint -> resolve langsung ke koordinat node QR
        if (!string.IsNullOrWhiteSpace(dto.QrCode))
        {
            var normalizedQr = dto.QrCode.Trim();
            var qrNode = graph.Nodes.Values.FirstOrDefault(
                n => !string.IsNullOrWhiteSpace(n.QrCode) &&
                     string.Equals(n.QrCode, normalizedQr, StringComparison.OrdinalIgnoreCase));

            if (qrNode is null)
                throw new HubException($"QR Checkpoint '{normalizedQr}' tidak ditemukan pada gudang ini.");

            finalX = qrNode.X;
            finalY = qrNode.Y;
            nearestNodeId = qrNode.Id;

            if (graph.Adjacency.TryGetValue(qrNode.Id, out var edges) && edges.Count > 0)
                nearestEdgeId = edges[0].Edge.Id;
        }
        // 2. Jika koordinat mentah (x, y) -> jalankan MapMatchingService
        else if (dto.X.HasValue && dto.Y.HasValue)
        {
            var matched = mapMatcher.SnapToNearestEdge(graph, dto.X.Value, dto.Y.Value);
            finalX = matched.SnappedX;
            finalY = matched.SnappedY;
            nearestEdgeId = matched.NearestEdgeId;
            nearestNodeId = matched.NearestNodeId;
        }
        else
        {
            throw new HubException("Kirimkan QrCode atau pasangan koordinat (X, Y).");
        }

        var position = new OperatorPositionDto(
            UserId: userId,
            Username: username,
            FullName: fullName,
            WarehouseId: dto.WarehouseId,
            X: finalX,
            Y: finalY,
            NearestEdgeId: nearestEdgeId,
            NearestNodeId: nearestNodeId,
            VehicleMode: dto.VehicleMode,
            UpdatedAt: DateTimeOffset.UtcNow);

        await liveStateStore.SavePositionAsync(position, Context.ConnectionAborted);

        await Clients.Group(GroupName(dto.WarehouseId))
            .SendAsync("OperatorMoved", position, Context.ConnectionAborted);

        return position;
    }
}