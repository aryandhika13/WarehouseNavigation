namespace WarehouseNav.Domain.ValueObjects;

public readonly record struct Coordinate2D
{
    public double X { get; }
    public double Y { get; }

    public Coordinate2D(double x, double y)
    {
        if (double.IsNaN(x) || double.IsInfinity(x))
            throw new ArgumentOutOfRangeException(nameof(x), "Koordinat X harus berupa angka finite.");
        if (double.IsNaN(y) || double.IsInfinity(y))
            throw new ArgumentOutOfRangeException(nameof(y), "Koordinat Y harus berupa angka finite.");

        X = x;
        Y = y;
    }

    public double DistanceTo(Coordinate2D other)
    {
        var dx = other.X - X;
        var dy = other.Y - Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    public override string ToString() => $"({X:0.##}, {Y:0.##})";
}