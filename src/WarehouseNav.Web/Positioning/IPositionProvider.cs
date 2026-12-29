namespace WarehouseNav.Web.Positioning;

public sealed record PositionReading(double? X, double? Y, string? QrCode, string Source);

public interface IPositionProvider : IAsyncDisposable
{
    string Name { get; }
    bool IsRunning { get; }
    event Func<PositionReading, Task>? OnPositionChanged;
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync();
}