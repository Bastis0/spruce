using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Spruce.Linux.Editor;

/// <summary>
/// Colour swatch of the property bar: a click opens a small popup with the palette and a hex box. With
/// <see cref="AllowNone"/> the colour may also be null ("no fill"), shown as a struck-through swatch.
/// </summary>
public partial class ColorPickerButton : UserControl
{
    public static readonly StyledProperty<string?> ColorProperty =
        AvaloniaProperty.Register<ColorPickerButton, string?>(nameof(Color), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> AllowNoneProperty =
        AvaloniaProperty.Register<ColorPickerButton, bool>(nameof(AllowNone));

    /// <summary>The eyedropper next to the swatch was clicked; the window answers by picking from the canvas.</summary>
    public static readonly RoutedEvent<PickColorEventArgs> PickRequestedEvent =
        RoutedEvent.Register<ColorPickerButton, PickColorEventArgs>(nameof(PickRequested), RoutingStrategies.Bubble);

    public event EventHandler<PickColorEventArgs> PickRequested
    {
        add => AddHandler(PickRequestedEvent, value);
        remove => RemoveHandler(PickRequestedEvent, value);
    }

    public ColorPickerButton()
    {
        InitializeComponent();
        foreach (var color in EditorViewModel.Palette)
        {
            var swatch = new Button
            {
                Width = 22, Height = 22, MinHeight = 0, Padding = default, Margin = new Thickness(2), Focusable = false,
                Background = new SolidColorBrush(Avalonia.Media.Color.Parse(color)),
            };
            ToolTip.SetTip(swatch, color);
            swatch.Click += (_, _) => Choose(color);
            Swatches.Children.Add(swatch);
        }
        NoneButton.Click += (_, _) => Choose(null);
        DropperButton.Click += (_, _) =>
        {
            Toggle.Flyout?.Hide();
            RaiseEvent(new PickColorEventArgs(hex => SetCurrentValue(ColorProperty, hex)) { RoutedEvent = PickRequestedEvent, Source = this });
        };
        Hex.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            TakeHex();
            Toggle.Flyout?.Hide();
            e.Handled = true;
        };
        Hex.LostFocus += (_, _) => TakeHex();
        UpdateSwatch();
    }

    /// <summary>#RRGGBB, or null for "none" when <see cref="AllowNone"/> is set.</summary>
    public string? Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public bool AllowNone
    {
        get => GetValue(AllowNoneProperty);
        set => SetValue(AllowNoneProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColorProperty || change.Property == AllowNoneProperty) UpdateSwatch();
    }

    private void Choose(string? color)
    {
        SetCurrentValue(ColorProperty, color);
        Toggle.Flyout?.Hide();
    }

    /// <summary>Only what the user typed goes back: an untouched box never writes.</summary>
    private void TakeHex()
    {
        if ((Hex.Text ?? "") != (Color ?? "")) SetCurrentValue(ColorProperty, Hex.Text);
    }

    private void UpdateSwatch()
    {
        if (NoneButton is null) return;
        NoneButton.IsVisible = AllowNone;
        var known = Avalonia.Media.Color.TryParse(Color ?? "", out var parsed);
        Chip.Background = known ? new SolidColorBrush(parsed) : Brushes.White;
        NoneMark.IsVisible = !known; // an unusable value shows as "none" until the model corrects it
        Hex.Text = Color ?? "";
    }
}

/// <summary>Raised by a swatch that wants a colour from the picture; <see cref="Apply"/> sets that swatch's colour.</summary>
public sealed class PickColorEventArgs(Action<string> apply) : RoutedEventArgs
{
    public Action<string> Apply { get; } = apply;
}
