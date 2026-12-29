using Spruce.Core.Geometry;

namespace Spruce.Linux.Capture;

/// <summary>Pointer, drag and keyboard of one monitor's overlay, all in image pixels.</summary>
public sealed class OverlayState(PixelRect part)
{
    private PixelPoint? start;

    public PixelRect Part => part;
    public PixelPoint Cursor { get; private set; } = new(part.X + part.W / 2, part.Y + part.H / 2);
    public bool Dragging => start is not null;

    /// <summary>What Enter or releasing would take: the dragged region, or the whole monitor while nothing is dragged.</summary>
    public PixelRect Active
    {
        get
        {
            if (start is not { } from) return part;
            var r = PixelRectMath.Normalize(from, Cursor);
            return PixelRectMath.IsClick(r) ? part : r;
        }
    }

    public void Move(PixelPoint p) => Cursor = PixelRectMath.Clamp(p, part);

    public void Press(PixelPoint p)
    {
        Move(p);
        start = Cursor;
    }

    public PixelRect Release(PixelPoint p)
    {
        Move(p);
        var chosen = Active;
        start = null;
        return chosen;
    }

    public void Nudge(int dx, int dy) => Move(new PixelPoint(Cursor.X + dx, Cursor.Y + dy));
}
