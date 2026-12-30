using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Web.Services;

public sealed class WarehouseApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private string? _lastMapETag;
    private WarehouseMapDto? _cachedMap;

    public async Task<(LoginResponseDto? Data, string? Error)> LoginAsync(string username, string password)
    {
        var resp = await http.PostAsJsonAsync("api/auth/login", new LoginRequestDto(username, password), JsonOptions);
        if (!resp.IsSuccessStatusCode)
            return (null, "Username atau password salah.");

        var data = await resp.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOptions);
        return (data, null);
    }

    public async Task<IReadOnlyList<WarehouseSummaryDto>> GetWarehousesAsync()
    {
        var result = await http.GetFromJsonAsync<List<WarehouseSummaryDto>>("api/warehouses", JsonOptions);
        return result ?? [];
    }

    public async Task<WarehouseMapDto?> GetMapAsync(Guid warehouseId, bool forceRefresh = false)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"api/warehouses/{warehouseId}/map");
        if (!forceRefresh && !string.IsNullOrEmpty(_lastMapETag) && _cachedMap?.Id == warehouseId)
            req.Headers.TryAddWithoutValidation("If-None-Match", _lastMapETag);

        var resp = await http.SendAsync(req);
        if (resp.StatusCode == HttpStatusCode.NotModified && _cachedMap is not null)
            return _cachedMap;

        resp.EnsureSuccessStatusCode();

        _cachedMap = await resp.Content.ReadFromJsonAsync<WarehouseMapDto>(JsonOptions);
        _lastMapETag = resp.Headers.ETag?.Tag;
        return _cachedMap;
    }

    public async Task<IReadOnlyList<InventorySearchResultDto>> SearchInventoryAsync(Guid warehouseId, string query)
    {
        var url = $"api/inventory/search?warehouseId={warehouseId}&q={Uri.EscapeDataString(query)}";
        var result = await http.GetFromJsonAsync<List<InventorySearchResultDto>>(url, JsonOptions);
        return result ?? [];
    }

    public async Task<(RouteResponseDto? Route, string? Error)> ComputeRouteAsync(RouteRequestDto request)
    {
        var resp = await http.PostAsJsonAsync("api/navigation/route", request, JsonOptions);
        if (!resp.IsSuccessStatusCode)
            return (null, await ReadErrorMessageAsync(resp));

        var route = await resp.Content.ReadFromJsonAsync<RouteResponseDto>(JsonOptions);
        return (route, null);
    }

    public async Task<(int? NewVersion, string? Error)> UpdateLayoutAsync(Guid warehouseId, UpdateLayoutRequestDto request)
    {
        var resp = await http.PutAsJsonAsync($"api/warehouses/{warehouseId}/layout", request, JsonOptions);
        if (!resp.IsSuccessStatusCode)
            return (null, await ReadErrorMessageAsync(resp));

        _lastMapETag = null;
        _cachedMap = null;

        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var version = doc.TryGetProperty("layoutVersion", out var v) ? v.GetInt32() : (int?)null;
        return (version, null);
    }

    public async Task<(ObstacleEventDto? Event, string? Error)> ReportObstacleAsync(CreateObstacleDto request)
    {
        var resp = await http.PostAsJsonAsync("api/obstacles", request, JsonOptions);
        if (!resp.IsSuccessStatusCode)
            return (null, await ReadErrorMessageAsync(resp));

        _lastMapETag = null;
        var data = await resp.Content.ReadFromJsonAsync<ObstacleEventDto>(JsonOptions);
        return (data, null);
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage resp)
    {
        try
        {
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            if (body.TryGetProperty("message", out var msg))
                return msg.GetString() ?? $"HTTP {(int)resp.StatusCode}";
        }
        catch { }

        return $"Permintaan gagal (HTTP {(int)resp.StatusCode}).";
    }
}