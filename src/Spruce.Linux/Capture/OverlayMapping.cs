using Spruce.Core.Geometry;

namespace Spruce.Linux.Capture;

/// <summary>Between the helper's screens (X coordinates) and the captured picture (image pixels).</summary>
public static class OverlayMapping
{
    /// <summary>The part of the picture that shows <paramref name="screen"/>; the picture spans the bounds of all screens.</summary>
    public static PixelRect ScreenPart(PixelRect screen, IReadOnlyList<PixelRect> screens, int imageWidth, int imageHeight)
    {
        var all = VirtualScreen.Bounds(screens);
        double fx = (double)imageWidth / all.W, fy = (double)imageHeight / all.H;
        // round the edges, not the sizes, so neighbouring screens neither overlap nor drift apart
        int x0 = (int)Math.Round((screen.X - all.X) * fx), y0 = (int)Math.Round((screen.Y - all.Y) * fy);
        int x1 = (int)Math.Round((screen.X + screen.W - all.X) * fx), y1 = (int)Math.Round((screen.Y + screen.H - all.Y) * fy);
        return new PixelRect(x0, y0, Math.Min(x1, imageWidth) - x0, Math.Min(y1, imageHeight) - y0);
    }

    /// <summary>A pointer position in the overlay window as a pixel of the picture, kept inside <paramref name="part"/>.</summary>
    public static PixelPoint ToImagePoint(double x, double y, double viewWidth, double viewHeight, PixelRect part) =>
        PixelRectMath.Clamp(
            new PixelPoint(part.X + (int)Math.Floor(x * part.W / viewWidth), part.Y + (int)Math.Floor(y * part.H / viewHeight)), part);
}
