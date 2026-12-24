namespace Spruce.Core.Geometry;

/// <summary>Pure math between screen space (origin = primary monitor, may be negative) and bitmap space (origin = top-left of the virtual-screen shot).</summary>
public static class VirtualScreen
{
    /// <summary>Smallest rectangle enclosing all monitors.</summary>
    public static PixelRect Bounds(IReadOnlyList<PixelRect> monitors)
    {
        if (monitors.Count == 0) throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        foreach (var m in monitors)
        {
            left = Math.Min(left, m.X);
            top = Math.Min(top, m.Y);
            right = Math.Max(right, m.X + m.W);
            bottom = Math.Max(bottom, m.Y + m.H);
        }
        return new PixelRect(left, top, right - left, bottom - top);
    }

    public static PixelPoint ToBitmapPoint(PixelPoint screenPoint, PixelRect virtualBounds)
        => new(screenPoint.X - virtualBounds.X, screenPoint.Y - virtualBounds.Y);

    public static PixelRect ToBitmapRect(PixelRect screenRect, PixelRect virtualBounds)
        => new(screenRect.X - virtualBounds.X, screenRect.Y - virtualBounds.Y, screenRect.W, screenRect.H);

    /// <summary>True when the rectangle overlaps at least one monitor (the bounding box alone is wrong for L-shaped layouts with gaps).</summary>
    public static bool IntersectsAnyMonitor(PixelRect rect, IReadOnlyList<PixelRect> monitors)
    {
        if (rect.W <= 0 || rect.H <= 0) return false;
        foreach (var m in monitors)
            if (PixelRectMath.Intersect(rect, m) is not null) return true;
        return false;
    }
}
