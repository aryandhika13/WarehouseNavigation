using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Web.Services;

public sealed class WarehouseHubClient(IConfiguration config, AuthStateService authState) : IAsyncDisposable
{
    private HubConnection? _connection;
    private Guid? _joinedWarehouseId;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public event Action<OperatorPositionDto>? OnOperatorMoved;
    public event Action<ObstacleEventDto>? OnObstacleUpdated;
    public event Action<string>? OnConnectionStateChanged;

    public async Task<IReadOnlyList<OperatorPositionDto>> ConnectAndJoinAsync(Guid warehouseId)
    {
        if (_connection is null)
        {
            var baseUrl = (config["ApiBaseUrl"] ?? "http://localhost:5000/").TrimEnd('/');
            var hubUrl = $"{baseUrl}/hubs/warehouse";

            _connection = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult(authState.AccessToken);
                })
                .AddJsonProtocol(opt =>
                {
                    opt.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                })
                .WithAutomaticReconnect()
                .Build();

            _connection.On<OperatorPositionDto>("OperatorMoved", pos => OnOperatorMoved?.Invoke(pos));
            _connection.On<ObstacleEventDto>("ObstacleUpdated", obs => OnObstacleUpdated?.Invoke(obs));

            _connection.Reconnecting += _ =>
            {
                OnConnectionStateChanged?.Invoke("Reconnecting...");
                return Task.CompletedTask;
            };

            _connection.Reconnected += async _ =>
            {
                OnConnectionStateChanged?.Invoke("Connected");
                if (_joinedWarehouseId.HasValue)
                    await _connection.InvokeAsync<List<OperatorPositionDto>>("JoinWarehouseGroup", _joinedWarehouseId.Value);
            };

            _connection.Closed += _ =>
            {
                OnConnectionStateChanged?.Invoke("Disconnected");
                return Task.CompletedTask;
            };
        }

        if (_connection.State == HubConnectionState.Disconnected)
        {
            await _connection.StartAsync();
            OnConnectionStateChanged?.Invoke("Connected");
        }

        _joinedWarehouseId = warehouseId;
        var active = await _connection.InvokeAsync<List<OperatorPositionDto>>("JoinWarehouseGroup", warehouseId);
        return active ?? [];
    }

    public async Task<OperatorPositionDto?> SendPositionAsync(UpdatePositionDto dto)
    {
        if (_connection is null || _connection.State != HubConnectionState.Connected)
            return null;

        return await _connection.InvokeAsync<OperatorPositionDto?>("UpdatePosition", dto);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}