namespace WarehouseNav.Web.Rendering;

public readonly record struct Point2F(float X, float Y);

public sealed class MapCameraController
{
    private const float IsoCos = 0.8660254f; // cos(30°)
    private const float IsoSin = 0.5f;       // sin(30°)

    public float OffsetX { get; set; } = 40f;
    public float OffsetY { get; set; } = 40f;
    public float Zoom { get; set; } = 22f; // piksel per meter
    public float MinZoom { get; set; } = 6f;
    public float MaxZoom { get; set; } = 90f;

    public void Pan(float deltaScreenX, float deltaScreenY)
    {
        OffsetX += deltaScreenX;
        OffsetY += deltaScreenY;
    }

    public void ZoomAt(float factor, float pivotScreenX, float pivotScreenY)
    {
        var oldZoom = Zoom;
        var newZoom = Math.Clamp(oldZoom * factor, MinZoom, MaxZoom);
        var ratio = newZoom / oldZoom;

        OffsetX = pivotScreenX - ((pivotScreenX - OffsetX) * ratio);
        OffsetY = pivotScreenY - ((pivotScreenY - OffsetY) * ratio);
        Zoom = newZoom;
    }

    public void FitToScreen(float viewportWidth, float viewportHeight, double worldWidth, double worldHeight, bool isIsometric)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || worldWidth <= 0 || worldHeight <= 0)
            return;

        const float padding = 48f;
        var availW = Math.Max(100f, viewportWidth - (padding * 2));
        var availH = Math.Max(100f, viewportHeight - (padding * 2));

        if (!isIsometric)
        {
            Zoom = Math.Clamp(Math.Min(availW / (float)worldWidth, availH / (float)worldHeight), MinZoom, MaxZoom);
            OffsetX = (viewportWidth - ((float)worldWidth * Zoom)) / 2f;
            OffsetY = (viewportHeight - ((float)worldHeight * Zoom)) / 2f;
        }
        else
        {
            var isoSpanX = ((float)worldWidth + (float)worldHeight) * IsoCos;
            var isoSpanY = ((float)worldWidth + (float)worldHeight) * IsoSin + 5f;
            Zoom = Math.Clamp(Math.Min(availW / isoSpanX, availH / isoSpanY), MinZoom, MaxZoom);

            var centerIsoX = ((float)worldWidth - (float)worldHeight) * IsoCos * 0.5f * Zoom;
            var centerIsoY = ((float)worldWidth + (float)worldHeight) * IsoSin * 0.5f * Zoom;
            OffsetX = (viewportWidth / 2f) - centerIsoX;
            OffsetY = (viewportHeight / 2f) - centerIsoY + (Zoom * 1.5f);
        }
    }

    public Point2F WorldToScreen(double worldX, double worldY, bool isIsometric, double elevationMeters = 0)
    {
        if (!isIsometric)
        {
            return new Point2F(
                OffsetX + ((float)worldX * Zoom),
                OffsetY + ((float)worldY * Zoom));
        }

        var sx = ((float)(worldX - worldY) * IsoCos * Zoom) + OffsetX;
        var sy = (((float)(worldX + worldY) * IsoSin) - (float)elevationMeters) * Zoom + OffsetY;
        return new Point2F(sx, sy);
    }

    public (double WorldX, double WorldY) ScreenToWorld(float screenX, float screenY, bool isIsometric)
    {
        if (!isIsometric)
            return ((screenX - OffsetX) / Zoom, (screenY - OffsetY) / Zoom);

        var rx = (screenX - OffsetX) / (IsoCos * Zoom);
        var ry = (screenY - OffsetY) / (IsoSin * Zoom);
        return ((rx + ry) * 0.5, (ry - rx) * 0.5);
    }
}