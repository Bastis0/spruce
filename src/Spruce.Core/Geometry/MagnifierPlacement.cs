namespace Spruce.Core.Geometry;

/// <summary>Where the overlay's magnifier sits: bottom right of the area, jumping away when the pointer gets close.</summary>
public static class MagnifierPlacement
{
    public static PixelRect Place(PixelPoint cursor, PixelRect area, int width, int height, int margin = 16, int avoidDistance = 200)
    {
        int right = area.X + area.W - margin - width, bottom = area.Y + area.H - margin - height;
        int left = area.X + margin, top = area.Y + margin;
        var bottomRight = new PixelRect(right, bottom, width, height);
        if (DistanceTo(bottomRight, cursor) >= avoidDistance) return bottomRight;

        var topLeft = new PixelRect(left, top, width, height);
        if (DistanceTo(topLeft, cursor) >= avoidDistance) return topLeft;

        // Both preferred corners are too close (small area): take whichever corner is farthest from the pointer.
        var best = bottomRight;
        double bestDistance = DistanceTo(bottomRight, cursor);
        foreach (var candidate in new[] { topLeft, new PixelRect(right, top, width, height), new PixelRect(left, bottom, width, height) })
        {
            double d = DistanceTo(candidate, cursor);
            if (d > bestDistance)
            {
                best = candidate;
                bestDistance = d;
            }
        }
        return best;
    }

    private static double DistanceTo(PixelRect r, PixelPoint p)
    {
        double dx = Math.Max(Math.Max(r.X - p.X, 0), p.X - (r.X + r.W - 1));
        double dy = Math.Max(Math.Max(r.Y - p.Y, 0), p.Y - (r.Y + r.H - 1));
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
