namespace WarehouseNav.Shared.Geometry;

public static class GridGeometryHelper
{
    public static double SnapToGrid(double value, double gridSizeMeters)
    {
        if (gridSizeMeters <= 0 || double.IsNaN(gridSizeMeters) || double.IsInfinity(gridSizeMeters))
            throw new ArgumentOutOfRangeException(nameof(gridSizeMeters), "Grid size harus lebih besar dari 0.");

        return Math.Round(value / gridSizeMeters, MidpointRounding.AwayFromZero) * gridSizeMeters;
    }

    public static (double X, double Y) SnapToGrid(double x, double y, double gridSizeMeters) =>
        (SnapToGrid(x, gridSizeMeters), SnapToGrid(y, gridSizeMeters));

    public static double EuclideanDistance(double x1, double y1, double x2, double y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}