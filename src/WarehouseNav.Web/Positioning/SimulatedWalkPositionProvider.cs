using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Web.Positioning;

public sealed class SimulatedWalkPositionProvider : IPositionProvider
{
    private IReadOnlyList<WaypointDto> _waypoints = [];
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public string Name => "Simulated Walk";
    public bool IsRunning { get; private set; }
    public event Func<PositionReading, Task>? OnPositionChanged;

    public void SetRouteWaypoints(IReadOnlyList<WaypointDto> waypoints) => _waypoints = waypoints;

    public Task StartAsync(CancellationToken ct = default)
    {
        if (IsRunning || _waypoints.Count < 2)
            return Task.CompletedTask;

        IsRunning = true;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _loopTask = RunWalkLoopAsync(_cts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        IsRunning = false;
        _cts?.Cancel();
        if (_loopTask is not null)
        {
            try { await _loopTask; } catch (OperationCanceledException) { }
        }
        _cts?.Dispose();
        _cts = null;
    }

    private async Task RunWalkLoopAsync(CancellationToken ct)
    {
        try
        {
            const double stepMeters = 1.2;
            var points = _waypoints.ToList();

            for (var i = 0; i < points.Count - 1 && !ct.IsCancellationRequested; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                var dist = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
                var steps = Math.Max(1, (int)Math.Ceiling(dist / stepMeters));

                for (var s = 0; s <= steps && !ct.IsCancellationRequested; s++)
                {
                    var t = (double)s / steps;
                    var x = a.X + ((b.X - a.X) * t);
                    var y = a.Y + ((b.Y - a.Y) * t);

                    if (OnPositionChanged is not null)
                        await OnPositionChanged.Invoke(new PositionReading(x, y, null, Name));

                    await Task.Delay(650, ct);
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            IsRunning = false;
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}