using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Spruce.App.Capture;
using Spruce.Core.Settings;
using CoreRect = Spruce.Core.Geometry.Rect;

namespace Spruce.App.Windowing;

/// <summary>Remembering and restoring window position and size, clamped to the current monitor layout. Shared by all windows.</summary>
public static class WindowPlacement
{
    /// <summary>Moves and sizes <paramref name="window"/> to <paramref name="wanted"/>, pulled onto a connected monitor.</summary>
    public static void Restore(Window window, WorkspaceWindowBounds wanted)
    {
        var fitted = wanted.FitInto(MonitorAreas(), window.MinWidth, window.MinHeight);
        window.Left = fitted.Left;
        window.Top = fitted.Top;
        window.Width = fitted.Width;
        window.Height = fitted.Height;
        if (fitted.Maximized) window.WindowState = WindowState.Maximized;
    }

    /// <summary>The window's current placement (the restore size when maximised or minimised); null when it is not usable.</summary>
    public static WorkspaceWindowBounds? Capture(Window window)
    {
        var b = window.WindowState == WindowState.Normal
            ? new WorkspaceWindowBounds(window.Left, window.Top, window.Width, window.Height)
            : new WorkspaceWindowBounds(window.RestoreBounds.Left, window.RestoreBounds.Top, window.RestoreBounds.Width, window.RestoreBounds.Height,
                window.WindowState == WindowState.Maximized);
        return double.IsFinite(b.Left) && double.IsFinite(b.Top) && b.Width > 0 && b.Height > 0 ? b : null;
    }

    /// <summary>Work areas of all monitors in device-independent pixels (each monitor's own DPI).</summary>
    public static IReadOnlyList<CoreRect> MonitorAreas()
    {
        try
        {
            var dpis = ScreenCapturer.Monitors();
            return System.Windows.Forms.Screen.AllScreens.Select(s =>
            {
                var dpi = dpis.FirstOrDefault(m => m.Bounds.X == s.Bounds.X && m.Bounds.Y == s.Bounds.Y)?.Dpi ?? 96u;
                var scale = dpi / 96.0;
                var a = s.WorkingArea;
                return new CoreRect(a.X / scale, a.Y / scale, a.Width / scale, a.Height / scale);
            }).ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error("Monitore konnten nicht ermittelt werden", ex);
            return [new CoreRect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)];
        }
    }
}
