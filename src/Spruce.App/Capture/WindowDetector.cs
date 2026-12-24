using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>Finds top-level windows via a Z-order walk (so the overlay itself can be skipped) and their child windows. No UI Automation.</summary>
public static class WindowDetector
{
    /// <summary>
    /// Frame rectangles of all real top-level windows, topmost first, each followed by its visible child windows (physical
    /// pixels, clipped to the parent, at most <see cref="WindowTree.MaxChildren"/> in total). Take it at the moment of the
    /// screen capture and hit-test against it, so highlights match the frozen picture and hovering needs no live queries.
    /// </summary>
    public static WindowTree Snapshot(IntPtr excludeWindow = default)
    {
        var nodes = new List<WindowNode>();
        var childCount = 0;
        var index = new Dictionary<IntPtr, int>();

        Native.EnumWindowsProc childCallback = (hWnd, _) =>
        {
            if (childCount >= WindowTree.MaxChildren) return false;
            // EnumChildWindows lists all descendants, parents before their children; a child of a skipped window is skipped too
            if (!index.TryGetValue(Native.GetParent(hWnd), out var parent) || !Native.IsWindowVisible(hWnd)) return true;
            if (!Native.GetWindowRect(hWnd, out var r)) return true;
            if (PixelRectMath.Intersect(new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top), nodes[parent].Bounds) is not { } clipped) return true;
            index[hWnd] = nodes.Count;
            nodes.Add(new WindowNode(clipped, parent));
            childCount++;
            return true;
        };
        Native.EnumWindowsProc topCallback = (hWnd, _) =>
        {
            if (hWnd == excludeWindow || !IsCandidate(hWnd) || FrameRect(hWnd) is not { W: > 0, H: > 0 } r) return true;
            index.Clear();
            index[hWnd] = nodes.Count;
            nodes.Add(new WindowNode(r, -1));
            if (childCount < WindowTree.MaxChildren) Native.EnumChildWindows(hWnd, childCallback, IntPtr.Zero);
            return true;
        };
        Native.EnumWindows(topCallback, IntPtr.Zero);
        GC.KeepAlive(topCallback);
        GC.KeepAlive(childCallback);
        return new WindowTree(nodes);
    }

    /// <summary>Frame rectangle of the foreground window, or null when it is not a real, visible window.</summary>
    public static PixelRect? ActiveWindowRect()
    {
        var hWnd = Native.GetForegroundWindow();
        if (hWnd == IntPtr.Zero || !IsCandidate(hWnd)) return null;
        return FrameRect(hWnd);
    }

    private static bool IsCandidate(IntPtr hWnd)
    {
        if (!Native.IsWindowVisible(hWnd) || Native.IsIconic(hWnd)) return false;
        if (Native.DwmGetWindowAttribute(hWnd, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
        long ex = Native.GetWindowLongPtr(hWnd, Native.GWL_EXSTYLE).ToInt64();
        // Click-through layered windows (other overlays, shadows) are not something the user "points at".
        if ((ex & Native.WS_EX_TRANSPARENT) != 0 && (ex & Native.WS_EX_LAYERED) != 0) return false;
        return !IsDesktopShell(hWnd);
    }

    /// <summary>The desktop itself (Progman / WorkerW) is not a window to pick; the monitor rectangle is the fallback instead.</summary>
    private static bool IsDesktopShell(IntPtr hWnd)
    {
        var buffer = new char[64];
        int n = Native.GetClassName(hWnd, buffer, buffer.Length);
        var name = new string(buffer, 0, Math.Max(n, 0));
        return name is "Progman" or "WorkerW";
    }

    private static PixelRect? FrameRect(IntPtr hWnd)
    {
        if (Native.DwmGetWindowAttribute(hWnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, Marshal.SizeOf<Native.RECT>()) != 0
            && !Native.GetWindowRect(hWnd, out r))
            return null;
        return new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }
}
