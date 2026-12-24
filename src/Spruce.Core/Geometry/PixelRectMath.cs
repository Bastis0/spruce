namespace Spruce.Core.Geometry;

/// <summary>Integer rectangle helpers for the capture overlay (selection, damage tracking).</summary>
public static class PixelRectMath
{
    /// <summary>Rectangle spanned by two pixels; both end pixels belong to it, so equal points give 1×1.</summary>
    public static PixelRect Normalize(PixelPoint a, PixelPoint b)
        => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X) + 1, Math.Abs(a.Y - b.Y) + 1);

    /// <summary>A selection smaller than 3×3 px is a click, not a region.</summary>
    public static bool IsClick(PixelRect r) => r.W < 3 && r.H < 3;

    public static PixelRect? Intersect(PixelRect a, PixelRect b)
    {
        int x0 = Math.Max(a.X, b.X), y0 = Math.Max(a.Y, b.Y);
        int x1 = Math.Min(a.X + a.W, b.X + b.W), y1 = Math.Min(a.Y + a.H, b.Y + b.H);
        return x1 > x0 && y1 > y0 ? new PixelRect(x0, y0, x1 - x0, y1 - y0) : null;
    }

    public static PixelRect Inflate(PixelRect r, int amount)
        => new(r.X - amount, r.Y - amount, r.W + 2 * amount, r.H + 2 * amount);

    /// <summary>The parts of <paramref name="a"/> not covered by <paramref name="b"/>, as up to four disjoint rectangles.</summary>
    public static IReadOnlyList<PixelRect> Subtract(PixelRect a, PixelRect b)
    {
        if (a.W <= 0 || a.H <= 0) return Array.Empty<PixelRect>();
        if (Intersect(a, b) is not { } i) return new[] { a };

        var parts = new List<PixelRect>(4);
        if (i.Y > a.Y) parts.Add(new PixelRect(a.X, a.Y, a.W, i.Y - a.Y));
        if (i.Y + i.H < a.Y + a.H) parts.Add(new PixelRect(a.X, i.Y + i.H, a.W, a.Y + a.H - (i.Y + i.H)));
        if (i.X > a.X) parts.Add(new PixelRect(a.X, i.Y, i.X - a.X, i.H));
        if (i.X + i.W < a.X + a.W) parts.Add(new PixelRect(i.X + i.W, i.Y, a.X + a.W - (i.X + i.W), i.H));
        return parts;
    }

    /// <summary>First rectangle (list is Z-ordered, topmost first) that contains the point.</summary>
    public static PixelRect? FirstContaining(IReadOnlyList<PixelRect> rects, PixelPoint p)
    {
        foreach (var r in rects)
            if (p.X >= r.X && p.X < r.X + r.W && p.Y >= r.Y && p.Y < r.Y + r.H) return r;
        return null;
    }

    /// <summary>Nearest point inside <paramref name="r"/>.</summary>
    public static PixelPoint Clamp(PixelPoint p, PixelRect r)
        => new(Math.Clamp(p.X, r.X, r.X + r.W - 1), Math.Clamp(p.Y, r.Y, r.Y + r.H - 1));
}
