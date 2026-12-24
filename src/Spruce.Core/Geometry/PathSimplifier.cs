namespace Spruce.Core.Geometry;

/// <summary>Ramer–Douglas–Peucker: removes points that lie within a tolerance of the line between their neighbours.</summary>
public static class PathSimplifier
{
    /// <summary>
    /// Returns a simplified copy of <paramref name="points"/>. First and last point always stay; every removed point was
    /// at most <paramref name="tolerance"/> away from the simplified path. Lists of fewer than three points are copied.
    /// </summary>
    public static List<Point> Simplify(IReadOnlyList<Point> points, double tolerance)
    {
        if (points.Count < 3) return points.ToList();

        var keep = new bool[points.Count];
        keep[0] = keep[^1] = true;

        // iterative stack instead of recursion: a long freehand stroke must not overflow the call stack
        var stack = new Stack<(int First, int Last)>();
        stack.Push((0, points.Count - 1));
        while (stack.Count > 0)
        {
            var (first, last) = stack.Pop();
            var farthest = -1;
            var farthestDistance = tolerance;
            for (var i = first + 1; i < last; i++)
            {
                var d = DistanceToSegment(points[i], points[first], points[last]);
                if (d > farthestDistance)
                {
                    farthestDistance = d;
                    farthest = i;
                }
            }
            if (farthest < 0) continue;
            keep[farthest] = true;
            stack.Push((first, farthest));
            stack.Push((farthest, last));
        }

        return points.Where((_, i) => keep[i]).ToList();
    }

    private static double DistanceToSegment(Point p, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        var lengthSquared = dx * dx + dy * dy;
        if (lengthSquared < 1e-12) return Math.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0, 1);
        double cx = a.X + t * dx, cy = a.Y + t * dy;
        return Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy));
    }
}
