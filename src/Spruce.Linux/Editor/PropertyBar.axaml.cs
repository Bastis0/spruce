using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Spruce.Core.Annotations;

namespace Spruce.Linux.Editor;

/// <summary>
/// The bar below the picture: the properties of the selected object or, with nothing selected, the defaults of the active
/// tool. All values live in the view model; this class guards the number boxes and marks the active line style.
/// </summary>
public partial class PropertyBar : UserControl
{
    private EditorViewModel? shown;

    public PropertyBar()
    {
        InitializeComponent();
        foreach (var box in new[] { NumberingBox, StepNumberBox, ContinueBox })
        {
            box.AddHandler(TextInputEvent, (_, e) => e.Handled = !(e.Text ?? "").All(char.IsDigit), RoutingStrategies.Tunnel);
            box.KeyDown += OnNumberKey;
        }
        // the mouse wheel steps the numbers, which is quicker than typing for a few steps
        NumberingBox.PointerWheelChanged += (_, e) => { if (Model is { } vm) vm.NumberingStart += e.Delta.Y > 0 ? 1 : -1; e.Handled = true; };
        StepNumberBox.PointerWheelChanged += (_, e) => { Model?.MoveSelectedStep(e.Delta.Y > 0 ? 1 : -1); e.Handled = true; }; // up = higher number = later
    }

    private EditorViewModel? Model => DataContext as EditorViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (shown is not null) shown.PropertyChanged -= OnModelChanged;
        shown = Model;
        if (shown is not null) shown.PropertyChanged += OnModelChanged;
        MarkDash();
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(EditorViewModel.SelectionDash)) MarkDash();
    }

    private void MarkDash()
    {
        var dash = shown?.SelectionDash;
        DashSolid.Classes.Set("active", dash == DashStyle.Solid);
        DashDashed.Classes.Set("active", dash == DashStyle.Dashed);
        DashDotted.Classes.Set("active", dash == DashStyle.Dotted);
    }

    /// <summary>Enter takes the number over, as leaving the box does: the window moves the focus back to the picture.</summary>
    private void OnNumberKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        RaiseEvent(new RoutedEventArgs(DoneTypingEvent));
        e.Handled = true;
    }

    public static readonly RoutedEvent<RoutedEventArgs> DoneTypingEvent =
        RoutedEvent.Register<PropertyBar, RoutedEventArgs>("DoneTyping", RoutingStrategies.Bubble);
}
