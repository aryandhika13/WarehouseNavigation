using System.Text.Json;
using Microsoft.JSInterop;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Web.Services;

public sealed class AuthStateService(IJSRuntime js)
{
    private const string StorageKey = "warehousenav_auth";

    public LoginResponseDto? CurrentUser { get; private set; }
    public bool IsAuthenticated => CurrentUser is not null && CurrentUser.ExpiresAt > DateTimeOffset.UtcNow;
    public string? AccessToken => IsAuthenticated ? CurrentUser?.AccessToken : null;

    public event Action? OnChange;

    public bool IsInRole(UserRole role) => IsAuthenticated && CurrentUser?.Role == role;

    public async Task InitializeAsync()
    {
        try
        {
            var raw = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var parsed = JsonSerializer.Deserialize<LoginResponseDto>(raw);
                if (parsed is not null && parsed.ExpiresAt > DateTimeOffset.UtcNow)
                    CurrentUser = parsed;
                else
                    await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
            }
        }
        catch
        {
            CurrentUser = null;
        }

        OnChange?.Invoke();
    }

    public async Task SetUserAsync(LoginResponseDto user)
    {
        CurrentUser = user;
        var json = JsonSerializer.Serialize(user);
        await js.InvokeVoidAsync("localStorage.setItem", StorageKey, json);
        OnChange?.Invoke();
    }

    public async Task LogoutAsync()
    {
        CurrentUser = null;
        await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
        OnChange?.Invoke();
    }
}