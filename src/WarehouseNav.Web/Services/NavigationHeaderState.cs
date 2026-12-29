namespace WarehouseNav.Web.Services;

public sealed class NavigationHeaderState
{
    public string? StatusBadgeText { get; private set; }
    public bool IsStatusActive { get; private set; }
    public bool ShowQrAction { get; private set; }
    public bool IsQrCameraRunning { get; private set; }
    public Func<Task>? OnToggleQrCamera { get; private set; }

    public event Action? OnChange;

    public void UpdateOperatorHeader(
        string? statusBadgeText,
        bool isStatusActive,
        bool isQrCameraRunning,
        Func<Task>? onToggleQrCamera)
    {
        StatusBadgeText = statusBadgeText;
        IsStatusActive = isStatusActive;
        ShowQrAction = onToggleQrCamera is not null;
        IsQrCameraRunning = isQrCameraRunning;
        OnToggleQrCamera = onToggleQrCamera;
        OnChange?.Invoke();
    }

    public void ClearOperatorHeader()
    {
        StatusBadgeText = null;
        IsStatusActive = false;
        ShowQrAction = false;
        IsQrCameraRunning = false;
        OnToggleQrCamera = null;
        OnChange?.Invoke();
    }
}

