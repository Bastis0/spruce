using Spruce.Core.Geometry;

namespace Spruce.Core.Settings;

/// <summary>Position and size of the workspace window in device-independent pixels.</summary>
public sealed record WorkspaceWindowBounds(double Left, double Top, double Width, double Height, bool Maximized = false)
{
    /// <summary>
    /// Fits the bounds into the monitor that holds most of them (the first area when none does), so a remembered
    /// position from a disconnected monitor can never put the window off-screen. Size is limited to that monitor.
    /// </summary>
    public WorkspaceWindowBounds FitInto(IReadOnlyList<Rect> areas, double minWidth, double minHeight)
    {
        if (areas.Count == 0) return this;
        var area = areas[0];
        var best = 0.0;
        foreach (var a in areas)
        {
            var overlapW = Math.Min(Left + Width, a.X + a.W) - Math.Max(Left, a.X);
            var overlapH = Math.Min(Top + Height, a.Y + a.H) - Math.Max(Top, a.Y);
            if (overlapW <= 0 || overlapH <= 0 || overlapW * overlapH <= best) continue;
            best = overlapW * overlapH;
            area = a;
        }

        var width = Math.Min(Math.Max(Width, minWidth), area.W);
        var height = Math.Min(Math.Max(Height, minHeight), area.H);
        var left = Math.Clamp(Left, area.X, area.X + area.W - width);
        var top = Math.Clamp(Top, area.Y, area.Y + area.H - height);
        return this with { Left = left, Top = top, Width = width, Height = height };
    }
}
