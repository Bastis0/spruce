using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>
/// The safety logic every full-screen overlay over a frozen screenshot needs (capture overlay, colour picker): a borderless
/// topmost window placed in physical pixels over the whole virtual screen, reliably brought to the foreground, and ended by
/// focus loss, a foreground change, right click or any failure in a handler, because a frozen topmost window must never linger.
/// Derived windows draw into <see cref="SurfaceElement"/> 1:1 (one bitmap pixel = one screen pixel), store their result and
/// call <see cref="EndOverlay"/>. While one is open, <see cref="ScreenOverlayGate"/> keeps other overlays from starting.
/// </summary>
public abstract class FrozenScreenOverlayWindow : Window
{
    private readonly PixelRect virtualBounds;
    private DispatcherTimer? foregroundWatch;
    private IntPtr expectedForeground;
    private bool placing;

    protected FrozenScreenOverlayWindow(PixelRect virtualBounds)
    {
        this.virtualBounds = virtualBounds;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        AllowsTransparency = false;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        // Rough DIP values only; the real placement is done in physical pixels once the handle exists.
        Left = virtualBounds.X;
        Top = virtualBounds.Y;
        Width = virtualBounds.W;
        Height = virtualBounds.H;

        Deactivated += (_, _) => Cancel(); // keys would be dead and a frozen topmost window must never linger
    }

    /// <summary>The window handle, valid after the source is initialised.</summary>
    protected IntPtr Handle { get; private set; }

    /// <summary>True once <see cref="EndOverlay"/> ran.</summary>
    protected bool IsFinished { get; private set; }

    /// <summary>The element the derived window draws its frozen picture into; sized to the virtual screen in device pixels.</summary>
    protected abstract FrameworkElement SurfaceElement { get; }

    /// <summary>The user gave up (focus lost, right click, failure): store "no result" and end the overlay.</summary>
    protected abstract void Cancel();

    /// <summary>Called once from <see cref="EndOverlay"/> before the window closes, e.g. to stop per-frame drawing.</summary>
    protected virtual void OnEnding() { }

    /// <summary>Ends the overlay (modal result true when <paramref name="accepted"/>); further calls do nothing.</summary>
    protected void EndOverlay(bool accepted)
    {
        if (IsFinished) return;
        IsFinished = true;
        foregroundWatch?.Stop();
        OnEnding();
        try
        {
            DialogResult = accepted;
        }
        catch (InvalidOperationException)
        {
            Close(); // not shown modally (yet): closing is all that is left to do
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Handle = new WindowInteropHelper(this).Handle;
        EnsurePlacement();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Guard(() =>
        {
            EnsurePlacement();
            Activate();
            Native.SetForegroundWindow(Handle);
            if (!IsActive) ForceForeground();
            Focus();
            Keyboard.Focus(this);
            StartForegroundWatch();
        });
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        Guard(() =>
        {
            e.Handled = true;
            Cancel();
        });
    }

    /// <summary>Windows may refuse SetForegroundWindow; borrowing the foreground thread's input queue is the usual workaround.</summary>
    private void ForceForeground()
    {
        uint foregroundThread = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out _);
        uint ownThread = Native.GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != ownThread && Native.AttachThreadInput(ownThread, foregroundThread, true);
        try
        {
            Native.SetForegroundWindow(Handle);
            Activate();
        }
        finally
        {
            if (attached) Native.AttachThreadInput(ownThread, foregroundThread, false);
        }
    }

    /// <summary>
    /// Safety net if activation did not work (no Deactivated event will ever come): end as soon as a different window than the
    /// one expected becomes foreground. Not started when the overlay is finished already; stopped by <see cref="EndOverlay"/>.
    /// </summary>
    private void StartForegroundWatch()
    {
        if (IsFinished) return;
        expectedForeground = IsActive ? Handle : Native.GetForegroundWindow();
        foregroundWatch = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(200) };
        foregroundWatch.Tick += (_, _) => Guard(() =>
        {
            (var cancel, expectedForeground) = CheckForeground(Native.GetForegroundWindow(), Handle, expectedForeground);
            if (cancel) Cancel();
        });
        foregroundWatch.Start();
    }

    /// <summary>
    /// One reading of the foreground watch: our own window becomes the expected one; another window than the expected one
    /// ends the overlay. No foreground window at all (zero, a transient state while Windows switches windows) is ignored.
    /// </summary>
    internal static (bool Cancel, IntPtr Expected) CheckForeground(IntPtr foreground, IntPtr own, IntPtr expected)
    {
        if (foreground == IntPtr.Zero) return (false, expected);
        if (foreground == own) return (false, own);
        return (foreground != expected, expected);
    }

    /// <summary>Any failure in an input handler must end the overlay: the app-wide handler would swallow it and leave a frozen full-screen window.</summary>
    protected void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLog.Error($"{GetType().Name}: Fehler in der Eingabebehandlung", ex);
            Cancel();
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // WPF has just moved the window to the rectangle Windows suggested for the new DPI; put it back.
        Guard(() =>
        {
            EnsurePlacement();
            ApplySurfaceSize();
        });
    }

    protected override void OnClosed(EventArgs e)
    {
        foregroundWatch?.Stop();
        base.OnClosed(e);
    }

    /// <summary>Covers the whole virtual screen in physical pixels, whatever DPI WPF believes the window has.</summary>
    protected void EnsurePlacement()
    {
        if (placing || Handle == IntPtr.Zero) return;
        placing = true;
        try
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, virtualBounds.X, virtualBounds.Y, virtualBounds.W, virtualBounds.H, Native.SWP_NOACTIVATE);
                if (Native.GetWindowRect(Handle, out var r)
                    && r.Left == virtualBounds.X && r.Top == virtualBounds.Y
                    && r.Right - r.Left == virtualBounds.W && r.Bottom - r.Top == virtualBounds.H)
                    break;
            }
        }
        finally
        {
            placing = false;
        }
    }

    /// <summary>The bitmap is drawn 1:1, so the surface element is sized to W×H device pixels in DIPs.</summary>
    protected void ApplySurfaceSize()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        SurfaceElement.Width = virtualBounds.W / dpi.DpiScaleX;
        SurfaceElement.Height = virtualBounds.H / dpi.DpiScaleY;
    }
}

/// <summary>
/// Only one full-screen overlay (capture selection or colour picker) at a time: a hotkey that fires while another is in progress
/// is ignored. Used on the UI thread.
/// </summary>
public static class ScreenOverlayGate
{
    private static bool busy;

    /// <summary>True when the caller may start an overlay flow and must call <see cref="Exit"/> afterwards; false when one is running.</summary>
    public static bool TryEnter()
    {
        if (busy) return false;
        busy = true;
        return true;
    }

    public static void Exit() => busy = false;
}
