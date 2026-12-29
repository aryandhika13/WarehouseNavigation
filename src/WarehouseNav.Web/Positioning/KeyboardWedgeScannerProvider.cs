using Microsoft.JSInterop;

namespace WarehouseNav.Web.Positioning;

public sealed class KeyboardWedgeScannerProvider(IJSRuntime js) : IPositionProvider
{
    private DotNetObjectReference<KeyboardWedgeScannerProvider>? _selfRef;

    public string Name => "Hardware Scanner";
    public bool IsRunning { get; private set; }
    public event Func<PositionReading, Task>? OnPositionChanged;

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (IsRunning) return;
        _selfRef ??= DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("warehousePositioning.startKeyboardWedge", ct, _selfRef);
        IsRunning = true;
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        await js.InvokeVoidAsync("warehousePositioning.stopKeyboardWedge");
        IsRunning = false;
    }

    [JSInvokable]
    public async Task HandleWedgeScan(string scannedCode)
    {
        if (string.IsNullOrWhiteSpace(scannedCode)) return;
        if (OnPositionChanged is not null)
            await OnPositionChanged.Invoke(new PositionReading(null, null, scannedCode.Trim(), Name));
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _selfRef?.Dispose();
    }
}