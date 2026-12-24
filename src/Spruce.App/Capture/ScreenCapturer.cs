using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SkiaSharp;
using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>Grabs the whole virtual screen in physical pixels (the process is Per-Monitor-DPI-Aware v2).</summary>
public static class ScreenCapturer
{
    /// <summary>Opaque BGRA bitmap covering all monitors; its origin is the top-left of the virtual screen.</summary>
    public static SKBitmap CaptureVirtualScreen(bool includeCursor = false)
    {
        var origin = new PixelPoint(Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN), Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN));
        int width = Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN);
        int height = Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN);
        if (width <= 0 || height <= 0) throw new InvalidOperationException("Virtueller Bildschirm hat keine Größe.");

        IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, oldObject = IntPtr.Zero;
        try
        {
            screenDc = Native.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) throw new InvalidOperationException("Bildschirmkontext nicht verfügbar.");
            memDc = Native.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) throw new InvalidOperationException("Speicherkontext konnte nicht erstellt werden.");

            var header = new Native.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<Native.BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // negative: top-down rows
                biPlanes = 1,
                biBitCount = 32,
                biCompression = Native.BI_RGB,
            };
            dib = Native.CreateDIBSection(screenDc, ref header, Native.DIB_RGB_COLORS, out var bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || bits == IntPtr.Zero) throw new InvalidOperationException("Bildpuffer konnte nicht erstellt werden.");
            oldObject = Native.SelectObject(memDc, dib);

            if (!Native.BitBlt(memDc, 0, 0, width, height, screenDc, origin.X, origin.Y, Native.SRCCOPY | Native.CAPTUREBLT))
                throw new InvalidOperationException("Bildschirminhalt konnte nicht kopiert werden.");

            if (includeCursor) DrawCursor(memDc, origin);

            // The DIB's alpha bytes are undefined; view it as opaque and copy it into an owned bitmap with alpha 255.
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            using var view = new SKBitmap();
            if (!view.InstallPixels(info, bits, width * 4)) throw new InvalidOperationException("Bildpuffer konnte nicht gelesen werden.");

            var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
            try
            {
                using var canvas = new SKCanvas(result);
                using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
                using var viewImage = SKImage.FromBitmap(view);
                canvas.DrawImage(viewImage, 0, 0, new SKSamplingOptions(), paint);
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }
        finally
        {
            if (memDc != IntPtr.Zero && oldObject != IntPtr.Zero) Native.SelectObject(memDc, oldObject);
            if (dib != IntPtr.Zero) Native.DeleteObject(dib);
            if (memDc != IntPtr.Zero) Native.DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static void DrawCursor(IntPtr memDc, PixelPoint origin)
    {
        var ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf<Native.CURSORINFO>() };
        if (!Native.GetCursorInfo(ref ci) || (ci.flags & Native.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero) return;
        if (!Native.GetIconInfo(ci.hCursor, out var icon)) return;
        try
        {
            Native.DrawIconEx(memDc, ci.ptScreenPos.X - icon.xHotspot - origin.X, ci.ptScreenPos.Y - icon.yHotspot - origin.Y,
                ci.hCursor, 0, 0, 0, IntPtr.Zero, Native.DI_NORMAL);
        }
        finally
        {
            if (icon.hbmMask != IntPtr.Zero) Native.DeleteObject(icon.hbmMask);
            if (icon.hbmColor != IntPtr.Zero) Native.DeleteObject(icon.hbmColor);
        }
    }

    /// <summary>Copy of <paramref name="bitmapRect"/> (bitmap space), clamped to the bitmap.</summary>
    public static SKBitmap Crop(SKBitmap virtualShot, PixelRect bitmapRect)
    {
        int x0 = Math.Max(0, bitmapRect.X), y0 = Math.Max(0, bitmapRect.Y);
        int x1 = Math.Min(virtualShot.Width, bitmapRect.X + bitmapRect.W), y1 = Math.Min(virtualShot.Height, bitmapRect.Y + bitmapRect.H);
        if (x1 <= x0 || y1 <= y0) throw new ArgumentException("Ausschnitt liegt außerhalb des Bildes.", nameof(bitmapRect));

        var result = new SKBitmap(new SKImageInfo(x1 - x0, y1 - y0, virtualShot.ColorType, virtualShot.AlphaType));
        try
        {
            using var canvas = new SKCanvas(result);
            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            using var image = SKImage.FromBitmap(virtualShot);
            canvas.DrawImage(image, SKRect.Create(x0, y0, x1 - x0, y1 - y0), SKRect.Create(0, 0, x1 - x0, y1 - y0), new SKSamplingOptions(), paint);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public static IReadOnlyList<MonitorInfo> Monitors()
    {
        var list = new List<MonitorInfo>();
        Native.MonitorEnumProc callback = (IntPtr hMonitor, IntPtr hdc, ref Native.RECT rect, IntPtr data) =>
        {
            var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
            if (!Native.GetMonitorInfo(hMonitor, ref mi)) return true;
            uint dpi = 96;
            if (Native.GetDpiForMonitor(hMonitor, Native.MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 && dpiX > 0) dpi = dpiX;
            var r = mi.rcMonitor;
            list.Add(new MonitorInfo(new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top), (mi.dwFlags & Native.MONITORINFOF_PRIMARY) != 0, dpi));
            return true;
        };
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return list;
    }
}
