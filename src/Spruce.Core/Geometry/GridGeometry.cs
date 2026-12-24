namespace Spruce.Core.Geometry;

/// <summary>
/// Pure math of the editor's drawing grid: the nearest grid point (snapping), which lines to draw and whether they are worth
/// drawing at all. The grid is laid over the picture in IMAGE pixels (multiples of the spacing from the top-left corner), so
/// it stays attached to the picture whatever the zoom. It is a view aid only and never part of an image.
/// </summary>
public static class GridGeometry
{
    public const int MinSpacing = 5;
    public const int MaxSpacing = 100;
    public const int DefaultSpacing = 20;
    public const int MinOpacityPercent = 10;
    public const int MaxOpacityPercent = 100;
    public const int DefaultOpacityPercent = 30;

    /// <summary>A grid whose lines would be closer than this many device pixels is not drawn (it would only be a grey haze).</summary>
    public const double MinDeviceSpacing = 4;

    public static int ClampSpacing(int spacing) => Math.Clamp(spacing, MinSpacing, MaxSpacing);

    public static int ClampOpacityPercent(int percent) => Math.Clamp(percent, MinOpacityPercent, MaxOpacityPercent);

    /// <summary>The nearest multiple of the spacing (a tie goes to the larger value); works for negative values too.</summary>
    public static double Snap(double value, int spacing)
    {
        var step = ClampSpacing(spacing);
        return Math.Floor(value / step + 0.5) * step + 0.0; // + 0.0 turns -0 into 0
    }

    /// <summary>The nearest grid intersection.</summary>
    public static Point Snap(Point p, int spacing) => new(Snap(p.X, spacing), Snap(p.Y, spacing));

    /// <summary>
    /// The multiples of the spacing strictly inside 0..<paramref name="extent"/> (image pixels): the lines to draw across the
    /// picture. The picture's own edge is its frame, not a grid line.
    /// </summary>
    public static IEnumerable<int> InteriorLines(int extent, int spacing)
    {
        var step = ClampSpacing(spacing);
        for (var position = step; position < extent; position += step) yield return position;
    }

    /// <summary><paramref name="zoom"/> is device pixels per image pixel.</summary>
    public static bool IsDrawable(int spacing, double zoom) => ClampSpacing(spacing) * zoom >= MinDeviceSpacing - 1e-9;

    /// <summary>
    /// The device-pixel positions of the lines across a picture whose edge is at <paramref name="originDevice"/> (device pixels,
    /// rounded to a whole pixel first, because the picture's own pixels start there), at <paramref name="zoom"/> device pixels
    /// per image pixel. Each is the centre of one device pixel (<see cref="CrispLine"/>). Fractional monitor scaling (125 %,
    /// 150 %) therefore never shifts a line off the picture's pixel boundary.
    /// </summary>
    public static IEnumerable<double> DeviceLines(int extent, int spacing, double originDevice, double zoom)
    {
        var origin = Math.Round(originDevice, MidpointRounding.AwayFromZero);
        foreach (var line in InteriorLines(extent, spacing)) yield return CrispLine(origin + line * zoom);
    }

    /// <summary>The coordinate that puts a 1 device pixel wide line exactly on one device pixel (its centre), so it stays crisp.</summary>
    public static double CrispLine(double devicePosition) => Math.Floor(devicePosition) + 0.5;
}
