using Microsoft.JSInterop;

namespace WarehouseNav.Web.Positioning;

public sealed class QrCameraPositionProvider(IJSRuntime js) : IPositionProvider
{
    private DotNetObjectReference<QrCameraPositionProvider>? _selfRef;
    private string _elementId = "qr-reader-container";
    private string? _lastQr;
    private DateTimeOffset _lastScanAt = DateTimeOffset.MinValue;

    public string Name => "QR Camera";
    public bool IsRunning { get; private set; }
    public event Func<PositionReading, Task>? OnPositionChanged;

    public void SetContainerElementId(string elementId) => _elementId = elementId;

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (IsRunning) return;
        _selfRef ??= DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("warehousePositioning.startQrCamera", ct, _elementId, _selfRef);
        IsRunning = true;
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        await js.InvokeVoidAsync("warehousePositioning.stopQrCamera");
        IsRunning = false;
    }

    [JSInvokable]
    public async Task HandleQrDecoded(string qrCode)
    {
        var now = DateTimeOffset.UtcNow;
        // Debounce 2 detik untuk kode QR yang sama
        if (string.Equals(_lastQr, qrCode, StringComparison.OrdinalIgnoreCase) &&
            (now - _lastScanAt).TotalSeconds < 2)
            return;

        _lastQr = qrCode;
        _lastScanAt = now;

        if (OnPositionChanged is not null)
            await OnPositionChanged.Invoke(new PositionReading(null, null, qrCode.Trim(), Name));
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _selfRef?.Dispose();
    }
}