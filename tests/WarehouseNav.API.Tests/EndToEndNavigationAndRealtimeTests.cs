using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.API.Tests;

public sealed class EndToEndNavigationAndRealtimeTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Login_GetMap_ComputeRoute_ReportObstacle_BroadcastsSignalR_AndReroutes()
    {
        using var client = factory.CreateClient();

        // 1. Login JWT sebagai Admin
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto("admin", "Pass123!"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var auth = await loginResp.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.AccessToken));
        Assert.NotNull(auth.DefaultWarehouseId);

        var warehouseId = auth.DefaultWarehouseId!.Value;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        // 2. Get Map & verifikasi ETag
        var mapResp = await client.GetAsync($"/api/warehouses/{warehouseId}/map");
        Assert.Equal(HttpStatusCode.OK, mapResp.StatusCode);
        Assert.NotNull(mapResp.Headers.ETag);

        var map = await mapResp.Content.ReadFromJsonAsync<WarehouseMapDto>(JsonOptions);
        Assert.NotNull(map);
        Assert.NotEmpty(map!.Nodes);
        Assert.NotEmpty(map.Edges);

        // 3. Cari SKU untuk mendapatkan TargetBinId
        var searchResults = await client.GetFromJsonAsync<List<InventorySearchResultDto>>(
            $"/api/inventory/search?warehouseId={warehouseId}&q=SKU-1001", JsonOptions);
        Assert.NotNull(searchResults);
        Assert.NotEmpty(searchResults!);

        var startNode = map.Nodes.First(n => n.Label == "Dock Inbound");
        var targetBin = searchResults[0];

        // 4. Hitung rute awal (Picker agar punya jalur alternatif dua arah)
        var routeReq = new RouteRequestDto(warehouseId, startNode.Id, [targetBin.StorageBinId], VehicleMode.Picker);
        var initialRouteResp = await client.PostAsJsonAsync("/api/navigation/route", routeReq, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, initialRouteResp.StatusCode);

        var initialRoute = await initialRouteResp.Content.ReadFromJsonAsync<RouteResponseDto>(JsonOptions);
        Assert.NotNull(initialRoute);
        Assert.NotEmpty(initialRoute!.EdgeIds);

        var edgeToBlock = initialRoute.EdgeIds[0];

        // 5. Koneksi ke SignalR Hub /hubs/warehouse dengan JWT & join group
        var obstacleReceivedTcs = new TaskCompletionSource<ObstacleEventDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hubUrl = new Uri(client.BaseAddress!, "/hubs/warehouse");

        await using var hub = new HubConnectionBuilder()
            .WithUrl(hubUrl, opt =>
            {
                opt.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                opt.AccessTokenProvider = () => Task.FromResult<string?>(auth.AccessToken);
            })
            .AddJsonProtocol(opt => opt.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

        hub.On<ObstacleEventDto>("ObstacleUpdated", evt => obstacleReceivedTcs.TrySetResult(evt));
        await hub.StartAsync();
        await hub.InvokeAsync<List<OperatorPositionDto>>("JoinWarehouseGroup", warehouseId);

        // 6. Report Obstacle pada salah satu edge di rute aktif
        var obstacleResp = await client.PostAsJsonAsync("/api/obstacles",
            new CreateObstacleDto(warehouseId, edgeToBlock, null, "Integration test obstacle"), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, obstacleResp.StatusCode);

        var createdObstacle = await obstacleResp.Content.ReadFromJsonAsync<ObstacleEventDto>(JsonOptions);
        Assert.NotNull(createdObstacle);

        try
        {
            // 7. Verifikasi SignalR menyiarkan ObstacleUpdated
            var broadcastEvt = await obstacleReceivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(createdObstacle!.ObstacleId, broadcastEvt.ObstacleId);
            Assert.Equal(edgeToBlock, broadcastEvt.EdgeId);
            Assert.Equal(ObstacleStatus.Active, broadcastEvt.Status);

            // 8. Hitung ulang rute (Reroute) -> edge yang terblokir tidak boleh dipakai lagi
            var rerouteResp = await client.PostAsJsonAsync("/api/navigation/route", routeReq, JsonOptions);
            Assert.Equal(HttpStatusCode.OK, rerouteResp.StatusCode);

            var rerouted = await rerouteResp.Content.ReadFromJsonAsync<RouteResponseDto>(JsonOptions);
            Assert.NotNull(rerouted);
            Assert.DoesNotContain(edgeToBlock, rerouted!.EdgeIds);
        }
        finally
        {
            // Bersihkan obstacle agar database lokal tetap bersih
            await client.PatchAsync($"/api/obstacles/{createdObstacle!.ObstacleId}/resolve", null);
        }
    }
}