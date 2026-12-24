using System;
using System.Windows;
using System.Windows.Interop;
using Spruce.App.Capture;
using Spruce.Core.Geometry;

namespace Spruce.App.Tray;

/// <summary>
/// Moves a window into the working-area corner next to the tray icon (on the monitor that holds the taskbar's
/// notification area). Used by the confirmation toast and by the collection window opened from the tray icon.
/// </summary>
internal static class TrayAnchor
{
    /// <summary>
    /// Places <paramref name="window"/> (its handle must exist) <paramref name="marginDip"/> device-independent pixels inside
    /// the corner at the tray, keeping its size. <paramref name="topmost"/> also raises it above normal windows; otherwise the
    /// z-order stays untouched. Never activates the window.
    /// </summary>
    public static void Place(Window window, int marginDip, bool topmost)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        var taskbar = Native.FindWindow("Shell_TrayWnd", null);
        var monitor = Native.MonitorFromWindow(taskbar != IntPtr.Zero ? taskbar : handle, Native.MONITOR_DEFAULTTOPRIMARY);
        var info = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(monitor, ref info)) return;
        var scale = Native.GetDpiForMonitor(monitor, Native.MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 ? dpiX / 96.0 : 1.0;
        var margin = (int)Math.Round(marginDip * scale);
        var flags = Native.SWP_NOACTIVATE | Native.SWP_NOSIZE | (topmost ? 0 : Native.SWP_NOZORDER);

        // twice: moving onto a monitor with another scaling makes WPF resize the window to that monitor's DPI
        for (var pass = 0; pass < 2; pass++)
        {
            if (!Native.GetWindowRect(handle, out var r)) return;
            var at = TrayCorner.Place(ToPixelRect(info.rcMonitor), ToPixelRect(info.rcWork), r.Right - r.Left, r.Bottom - r.Top, margin);
            if (r.Left == at.X && r.Top == at.Y) return;
            Native.SetWindowPos(handle, topmost ? Native.HWND_TOPMOST : IntPtr.Zero, at.X, at.Y, 0, 0, flags);
        }
    }

    private static PixelRect ToPixelRect(Native.RECT r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
}
