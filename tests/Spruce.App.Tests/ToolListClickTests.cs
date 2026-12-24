using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Spruce.App.Editor;
using Xunit;

namespace Spruce.App.Tests;

/// <summary>
/// The tool bar is a ListBox whose items must not take the keyboard focus (the tool shortcuts and Strg+Z belong to the
/// picture). WPF only selects a ListBoxItem on click when it can take the focus — so a click has to select the tool itself.
/// </summary>
public sealed class ToolListClickTests
{
    private static void OnSta(Action body)
    {
        Exception? failure = null;
        var thread = new System.Threading.Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>A tool bar like the editor's: items that cannot take the focus, laid out without a window.</summary>
    private static (ListBox List, ListBoxItem Second) BuildToolBar()
    {
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        var list = new ListBox { Focusable = false, ItemContainerStyle = itemStyle, ItemsSource = new[] { "auswahl", "pfeil", "rechteck" } };
        // no window: an explicit template keeps the test independent of the theme files
        list.Template = new ControlTemplate(typeof(ListBox)) { VisualTree = new FrameworkElementFactory(typeof(ItemsPresenter)) };
        list.ApplyTemplate();
        list.Measure(new Size(400, 40));
        list.Arrange(new Rect(0, 0, 400, 40));
        list.UpdateLayout();
        var second = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        return (list, second);
    }

    /// <summary>
    /// Raises a mouse press the way the input system does: the tunnelling PreviewMouseDown and, unless handled, the
    /// bubbling MouseDown. WPF turns these into the direct (Preview)MouseLeftButtonDown events on every element of the route.
    /// </summary>
    private static void Press(UIElement target, MouseButton button)
    {
        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        target.RaiseEvent(down);
        if (down.Handled) return;
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button) { RoutedEvent = Mouse.MouseDownEvent });
    }

    private static void Click(UIElement target) => Press(target, MouseButton.Left);

    [Fact]
    public void OhneEigeneBehandlung_WaehltWpfNichtFokussierbareEintraegeNichtAus() => OnSta(() =>
    {
        // The root cause of "no tool can be activated": documents the WPF behaviour the editor has to work around.
        var (list, second) = BuildToolBar();
        Click(second);
        Assert.Null(list.SelectedItem);
    });

    [Fact]
    public void KlickAufEinWerkzeug_WaehltEsAus() => OnSta(() =>
    {
        var (list, second) = BuildToolBar();
        object? picked = null;
        ToolListClicks.Attach(list, item => { picked = item; list.SelectedItem = item; });

        Click(second);

        Assert.Equal("pfeil", picked);
        Assert.Equal("pfeil", list.SelectedItem);
    });

    [Fact]
    public void KlickAufDasBereitsAktiveWerkzeug_MeldetEsErneut() => OnSta(() =>
    {
        // re-clicking the active tool must still reach the editor (it cancels crop or colour-picker mode)
        var (list, second) = BuildToolBar();
        var calls = 0;
        ToolListClicks.Attach(list, item => { calls++; list.SelectedItem = item; });

        Click(second);
        Click(second);

        Assert.Equal(2, calls);
    });

    [Fact]
    public void KlickNebenDieEintraege_WaehltNichts() => OnSta(() =>
    {
        var (list, _) = BuildToolBar();
        var calls = 0;
        ToolListClicks.Attach(list, _ => calls++);

        Click(list);

        Assert.Equal(0, calls);
        Assert.Null(list.SelectedItem);
    });

    [Fact]
    public void RechteMaustaste_WaehltNichts() => OnSta(() =>
    {
        var (list, second) = BuildToolBar();
        var calls = 0;
        ToolListClicks.Attach(list, _ => calls++);

        Press(second, MouseButton.Right);

        Assert.Equal(0, calls);
    });
}
