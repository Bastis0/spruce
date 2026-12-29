using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Spruce.Linux.Capture;

namespace Spruce.Linux.Editor;

/// <summary>The "Bildeffekte" side panel. All values live in <see cref="EffectsPanelViewModel"/>; this class shows the preview and guards the text boxes.</summary>
public partial class EffectsPanel : UserControl
{
    private EffectsPanelViewModel? shown;

    public EffectsPanel()
    {
        InitializeComponent();
        PreviewFrame.Background = Checker();
        ResizeBox.AddHandler(TextInputEvent, (_, e) => e.Handled = !(e.Text ?? "").All(char.IsDigit), RoutingStrategies.Tunnel);
        foreach (var box in new[] { WatermarkBox, ResizeBox })
            box.KeyDown += (_, e) =>
            {
                // Enter takes the entry over: the window moves the focus back to the picture
                if (e.Key != Key.Enter) return;
                RaiseEvent(new RoutedEventArgs(PropertyBar.DoneTypingEvent));
                e.Handled = true;
            };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (shown is not null) shown.PropertyChanged -= OnModelChanged;
        shown = DataContext as EffectsPanelViewModel;
        if (shown is not null) shown.PropertyChanged += OnModelChanged;
        ShowPreview();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(EffectsPanelViewModel.PreviewImage)) ShowPreview();
    }

    private void ShowPreview()
    {
        var old = Preview.Source as IDisposable;
        Preview.Source = shown?.PreviewImage is { } image ? SkiaBitmaps.ToAvalonia(image) : null;
        old?.Dispose();
    }

    private static DrawingBrush Checker()
    {
        var squares = new DrawingGroup();
        squares.Children.Add(new GeometryDrawing { Brush = Brushes.White, Geometry = new RectangleGeometry(new Rect(0, 0, 16, 16)) });
        var dark = new SolidColorBrush(Color.FromRgb(0xE4, 0xE6, 0xE4));
        squares.Children.Add(new GeometryDrawing { Brush = dark, Geometry = new RectangleGeometry(new Rect(0, 0, 8, 8)) });
        squares.Children.Add(new GeometryDrawing { Brush = dark, Geometry = new RectangleGeometry(new Rect(8, 8, 8, 8)) });
        return new DrawingBrush(squares) { TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute) };
    }
}
