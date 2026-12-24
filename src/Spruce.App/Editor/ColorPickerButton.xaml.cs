using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Spruce.App.Editor;

/// <summary>
/// Colour swatch of the property bar: a click opens a small popup with the palette and a hex box. With
/// <see cref="AllowNone"/> the colour may also be null ("no fill"), shown as a struck-through swatch.
/// </summary>
public partial class ColorPickerButton : UserControl
{
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(string), typeof(ColorPickerButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ColorPickerButton)d).UpdateSwatch()));

    public static readonly DependencyProperty AllowNoneProperty = DependencyProperty.Register(
        nameof(AllowNone), typeof(bool), typeof(ColorPickerButton), new PropertyMetadata(false, (d, _) => ((ColorPickerButton)d).UpdateSwatch()));

    public static readonly DependencyProperty SwatchBrushProperty = DependencyProperty.Register(
        nameof(SwatchBrush), typeof(Brush), typeof(ColorPickerButton));

    public static readonly DependencyProperty HasColorProperty = DependencyProperty.Register(
        nameof(HasColor), typeof(bool), typeof(ColorPickerButton), new PropertyMetadata(true));

    /// <summary>The eyedropper next to the swatch was clicked; the window answers by picking from the canvas.</summary>
    public static readonly RoutedEvent PickRequestedEvent = EventManager.RegisterRoutedEvent(
        nameof(PickRequested), RoutingStrategy.Bubble, typeof(EventHandler<PickColorEventArgs>), typeof(ColorPickerButton));

    public event EventHandler<PickColorEventArgs> PickRequested
    {
        add => AddHandler(PickRequestedEvent, value);
        remove => RemoveHandler(PickRequestedEvent, value);
    }

    public ColorPickerButton()
    {
        InitializeComponent();
        UpdateSwatch();
    }

    /// <summary>#RRGGBB, or null for "none" when <see cref="AllowNone"/> is set.</summary>
    public string? Color
    {
        get => (string?)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public bool AllowNone
    {
        get => (bool)GetValue(AllowNoneProperty);
        set => SetValue(AllowNoneProperty, value);
    }

    public Brush? SwatchBrush => (Brush?)GetValue(SwatchBrushProperty);

    public bool HasColor => (bool)GetValue(HasColorProperty);

    private void UpdateSwatch()
    {
        NoneButton.Visibility = AllowNone ? Visibility.Visible : Visibility.Collapsed;
        Brush? brush = null;
        try
        {
            if (!string.IsNullOrEmpty(Color)) brush = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(Color));
        }
        catch (System.FormatException)
        {
            // an unusable value shows as "none" until the model corrects it
        }
        SetValue(SwatchBrushProperty, brush);
        SetValue(HasColorProperty, brush is not null);
    }

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is string color) Color = color;
        Toggle.IsChecked = false;
    }

    private void Pipette_Click(object sender, RoutedEventArgs e)
    {
        Toggle.IsChecked = false;
        RaiseEvent(new PickColorEventArgs(PickRequestedEvent, this, hex => Color = hex));
    }

    private void None_Click(object sender, RoutedEventArgs e)
    {
        Color = null;
        Toggle.IsChecked = false;
    }

    private void Hex_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return)) return;
        ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Toggle.IsChecked = false;
        e.Handled = true;
    }
}

/// <summary>Raised by a swatch that wants a colour from the picture; <see cref="Apply"/> sets that swatch's colour.</summary>
public sealed class PickColorEventArgs(RoutedEvent routedEvent, object source, Action<string> apply) : RoutedEventArgs(routedEvent, source)
{
    public Action<string> Apply { get; } = apply;
}
