using System;

namespace Spruce.Core.Geometry;

/// <summary>
/// Where a window opens "at the tray icon": the corner of the monitor's working area next to the notification area.
/// The taskbar's side follows from the difference between the monitor and its working area (all in physical pixels).
/// </summary>
public static class TrayCorner
{
    /// <summary>
    /// Top-left of a <paramref name="width"/>×<paramref name="height"/> window placed <paramref name="margin"/> px inside the
    /// working-area corner at the tray: bottom-right for a taskbar at the bottom or right, top-right for one at the top,
    /// bottom-left for one at the left. A window larger than the working area keeps its top-left corner inside it.
    /// </summary>
    public static PixelPoint Place(PixelRect monitor, PixelRect work, int width, int height, int margin)
    {
        var taskbarTop = work.Y > monitor.Y;
        var taskbarLeft = work.X > monitor.X;

        var x = taskbarLeft ? work.X + margin : work.X + work.W - width - margin;
        var y = taskbarTop ? work.Y + margin : work.Y + work.H - height - margin;

        x = Math.Max(work.X, Math.Min(x, work.X + work.W - width));
        y = Math.Max(work.Y, Math.Min(y, work.Y + work.H - height));
        return new PixelPoint(Math.Max(work.X, x), Math.Max(work.Y, y));
    }
}
