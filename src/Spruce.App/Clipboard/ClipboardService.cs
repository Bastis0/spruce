using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;
using SkiaSharp;
using Spruce.Core.Imaging;

namespace Spruce.App.Clipboard;

/// <summary>
/// Puts a captured image on the Windows clipboard in four formats at once: "PNG", CF_DIBV5, CF_DIB and CF_HDROP.
/// Uses the Win32 clipboard API directly: WPF's DataObject cannot place a raw CF_DIBV5 (it only converts
/// BitmapSource and would drop the alpha channel). Every format is handed over as GlobalAlloc'd memory, so the
/// system owns the data and it survives process exit. Must be called on an STA (UI) thread; never shows a dialog.
/// </summary>
public static class ClipboardService
{
    private const uint CF_DIB = 8;
    private const uint CF_UNICODETEXT = 13;
    private const uint CF_HDROP = 15;
    private const uint CF_DIBV5 = 17;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const int MaxAttempts = 3;
    private const int RetryDelayMs = 80;
    private static readonly IntPtr HwndMessage = new(-3);

    private static uint pngFormat;
    private static HwndSource? owner;

    /// <summary>
    /// A null <paramref name="filePath"/> leaves out the file reference (CF_HDROP), e.g. when the file is stale.
    /// <paramref name="png"/>: the picture already encoded by <see cref="PngExporter.Encode"/> (the bytes that were saved), so it is not encoded twice.
    /// </summary>
    public static bool SetCapture(SKBitmap flattened, string? filePath, byte[]? png = null)
    {
        ArgumentNullException.ThrowIfNull(flattened);
        if (!IsSta("SetCapture")) return false;
        try
        {
            var entries = new List<(uint Format, byte[] Data)>
            {
                (PngFormat(), png ?? PngExporter.Encode(flattened, 96)),
                (CF_DIBV5, DibEncoder.ToDibV5(flattened)),
                (CF_DIB, DibEncoder.ToDib(flattened, SKColors.White)),
            };
            var fullPath = string.IsNullOrEmpty(filePath) ? null : Path.GetFullPath(filePath);
            if (fullPath is not null)
            {
                if (File.Exists(fullPath)) entries.Add((CF_HDROP, DropFiles(fullPath)));
                else AppLog.Write($"Clipboard SetCapture: file '{fullPath}' does not exist, leaving out the file-drop entry.");
            }
            return Publish(entries, "SetCapture");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AppLog.Error("Clipboard SetCapture failed", ex);
            return false;
        }
    }

    public static bool SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!IsSta("SetText")) return false;
        try
        {
            var data = Encoding.Unicode.GetBytes(text + "\0");
            return Publish(new List<(uint, byte[])> { (CF_UNICODETEXT, data) }, "SetText");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AppLog.Error("Clipboard SetText failed", ex);
            return false;
        }
    }

    /// <summary>The clipboard owner window needs a message pump on an STA thread; refuse (and log) anywhere else, in every build.</summary>
    private static bool IsSta(string what)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA) return true;
        AppLog.Write($"Clipboard {what} refused: not called on an STA thread.");
        return false;
    }

    private static bool Publish(List<(uint Format, byte[] Data)> entries, string what)
    {
        var hwnd = OwnerHandle();
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (TryPublish(hwnd, entries, out var error)) return true;
            if (attempt == MaxAttempts)
            {
                AppLog.Write($"Clipboard {what} gave up after {MaxAttempts} attempts (Win32 error {error}).");
                return false;
            }
            Thread.Sleep(RetryDelayMs);
        }
        return false;
    }

    /// <summary><paramref name="error"/> is read right at the failing call, before cleanup can overwrite it.</summary>
    private static bool TryPublish(IntPtr hwnd, List<(uint Format, byte[] Data)> entries, out int error)
    {
        error = 0;
        if (!OpenClipboard(hwnd))
        {
            error = Marshal.GetLastWin32Error();
            return false;
        }
        try
        {
            if (!EmptyClipboard())
            {
                error = Marshal.GetLastWin32Error();
                return false;
            }
            foreach (var (format, data) in entries)
            {
                var handle = ToGlobal(data, out error);
                if (handle == IntPtr.Zero) return false;
                if (SetClipboardData(format, handle) == IntPtr.Zero)
                {
                    error = Marshal.GetLastWin32Error();
                    GlobalFree(handle); // ownership was not transferred
                    return false;
                }
            }
            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static IntPtr ToGlobal(byte[] data, out int error)
    {
        error = 0;
        var handle = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)data.Length);
        if (handle == IntPtr.Zero)
        {
            error = Marshal.GetLastWin32Error();
            return IntPtr.Zero;
        }
        var ptr = GlobalLock(handle);
        if (ptr == IntPtr.Zero)
        {
            error = Marshal.GetLastWin32Error();
            GlobalFree(handle);
            return IntPtr.Zero;
        }
        Marshal.Copy(data, 0, ptr, data.Length);
        GlobalUnlock(handle);
        return handle;
    }

    /// <summary>DROPFILES header (20 bytes, wide chars) followed by the double-null-terminated path list.</summary>
    private static byte[] DropFiles(string path)
    {
        var names = Encoding.Unicode.GetBytes(path + "\0\0");
        var data = new byte[20 + names.Length];
        BitConverter.GetBytes(20).CopyTo(data, 0); // pFiles: offset of the file list
        BitConverter.GetBytes(1).CopyTo(data, 16); // fWide
        names.CopyTo(data, 20);
        return data;
    }

    private static uint PngFormat() => pngFormat != 0 ? pngFormat : pngFormat = RegisterClipboardFormat("PNG");

    // After EmptyClipboard a NULL owner makes SetClipboardData fail, so a hidden message-only window owns the data.
    private static IntPtr OwnerHandle() =>
        (owner ??= new HwndSource(new HwndSourceParameters("SpruceClipboardOwner") { ParentWindow = HwndMessage })).Handle;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}
