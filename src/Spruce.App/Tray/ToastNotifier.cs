using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Spruce.App.Capture;

namespace Spruce.App.Tray;

/// <summary>
/// Spruce's own small confirmation instead of the tray balloon: Windows 11 turns legacy balloons into toasts with a sound
/// that pile up in the notification centre (about twenty per Word document). One <see cref="ToastWindow"/> at the
/// bottom-right of the working area of the monitor holding the tray; it fades out after about 1.2 s (errors about 4 s), and
/// a new message replaces the current one. It never takes the focus. May be called from any thread.
/// </summary>
public sealed class ToastNotifier : IDisposable
{
    public static readonly TimeSpan InfoDuration = TimeSpan.FromMilliseconds(1200);
    public static readonly TimeSpan ErrorDuration = TimeSpan.FromSeconds(4);
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(300));
    private const int MarginPixels = 12;

    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer hold;
    private ToastWindow? window;
    private int generation;

    public ToastNotifier()
    {
        hold = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
        hold.Tick += (_, _) =>
        {
            hold.Stop();
            FadeOut();
        };
    }

    /// <summary>A routine confirmation, about 1.2 s.</summary>
    public void Show(string text) => Show(text, isError: false);

    /// <summary>A problem the user should notice, about 4 s.</summary>
    public void ShowError(string text) => Show(text, isError: true);

    public void Show(string text, bool isError)
    {
        if (dispatcher.CheckAccess()) ShowNow(text, isError);
        else dispatcher.BeginInvoke(() => ShowNow(text, isError));
    }

    private void ShowNow(string text, bool isError)
    {
        try
        {
            generation++;
            hold.Stop();
            window ??= new ToastWindow();
            window.BeginAnimation(UIElement.OpacityProperty, null); // a fade in progress ends: the new message replaces it
            window.Opacity = 1;
            window.Text = text;
            if (!window.IsVisible) window.Show(); // ShowActivated is false: no focus change
            window.UpdateLayout();
            TrayAnchor.Place(window, MarginPixels, topmost: true);
            hold.Interval = isError ? ErrorDuration : InfoDuration;
            hold.Start();
        }
        catch (Exception ex)
        {
            AppLog.Error($"Hinweis „{text}“ konnte nicht angezeigt werden", ex);
        }
    }

    /// <summary>
    /// Removes the note at once, so that a screenshot taken right after never contains it: the hold timer stops, a running fade
    /// is cancelled (the bumped generation also stops its completion handler), the window is hidden and <c>DwmFlush</c> waits for
    /// the next desktop composition, so the window is really gone from the screen before the caller reads the pixels. From another
    /// thread it waits for the UI thread. Does nothing when no note was ever shown. Never throws.
    /// </summary>
    public void HideNow()
    {
        if (dispatcher.CheckAccess()) HideNowOnUiThread();
        else dispatcher.Invoke(HideNowOnUiThread);
    }

    /// <summary>True while the note is on screen (or fading out).</summary>
    internal bool IsShowing => window is { IsVisible: true };

    private void HideNowOnUiThread()
    {
        try
        {
            generation++; // a fade in progress must not touch the window any more
            hold.Stop();
            if (window is not { IsVisible: true } w) return;
            w.BeginAnimation(UIElement.OpacityProperty, null);
            w.Hide();
            Native.DwmFlush(); // blocks until DWM has composed a frame without the window
        }
        catch (Exception ex)
        {
            AppLog.Error("Hinweis konnte nicht ausgeblendet werden", ex);
        }
    }

    private void FadeOut()
    {
        if (window is not { } w) return;
        var mine = generation;
        var fade = new DoubleAnimation(1, 0, FadeDuration);
        fade.Completed += (_, _) =>
        {
            if (mine == generation) w.Hide(); // a newer message took over meanwhile
        };
        w.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    public void Dispose()
    {
        hold.Stop();
        window?.Close();
        window = null;
    }
}
