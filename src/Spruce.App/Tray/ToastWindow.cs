using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Spruce.App.Capture;

namespace Spruce.App.Tray;

/// <summary>
/// The small confirmation next to the tray ("Aufnahme kopiert"): one line of text with a fir-green bar on the left.
/// Never activated, never focusable, click-through, topmost, no sound, not in the taskbar or Alt+Tab
/// (WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW). Shown and faded out by <see cref="ToastNotifier"/>.
/// </summary>
public sealed class ToastWindow : Window
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    private readonly TextBlock text;

    public ToastWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Top = -32000; // off screen until ToastNotifier puts it next to the tray
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Title = "Spruce";

        text = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            Foreground = Brush("TextBrush", Color.FromRgb(0x1C, 0x1F, 0x1D)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 7, 14, 8),
            MaxWidth = 420,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var bar = new Rectangle { Width = 4, Fill = Brush("AccentBrush", Color.FromRgb(0x1F, 0x5C, 0x3A)) };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(bar, Dock.Left);
        row.Children.Add(bar);
        row.Children.Add(text);

        Content = new Border
        {
            Margin = new Thickness(8), // room for the shadow
            Background = Brush("SurfaceBrush", Colors.White),
            BorderBrush = Brush("BorderBrush", Color.FromRgb(0xD8, 0xDC, 0xD9)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.18 },
            Child = row,
        };
    }

    public string Text
    {
        get => text.Text;
        set => text.Text = value;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        var style = (long)Native.GetWindowLongPtr(handle, Native.GWL_EXSTYLE);
        style |= WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW;
        Native.SetWindowLongPtr(handle, Native.GWL_EXSTYLE, new IntPtr(style));
    }

    private static Brush Brush(string key, Color fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
}
