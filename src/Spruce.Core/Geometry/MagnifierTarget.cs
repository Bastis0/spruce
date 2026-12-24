namespace Spruce.Core.Geometry;

/// <summary>Where a new magnifier's enlarged box goes: next to its source area at the lower right, kept inside the image.</summary>
public static class MagnifierTarget
{
    private const double Gap = 12;

    public static Rect Place(Rect source, double zoom, double imageWidth, double imageHeight)
    {
        var w = source.W * zoom;
        var h = source.H * zoom;
        var x = Math.Max(0, Math.Min(source.X + source.W + Gap, imageWidth - w));
        var y = Math.Max(0, Math.Min(source.Y + source.H + Gap, imageHeight - h));
        return new Rect(x, y, w, h);
    }
}
