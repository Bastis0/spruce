using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Spruce.App.Editor;

/// <summary>
/// Selects a tool when its toolbar button is clicked. The tool buttons are ListBox items that deliberately cannot take
/// the keyboard focus, so the tool shortcuts and Strg+Z keep reaching the picture. WPF, however, only selects a
/// ListBoxItem on click when the item can take the focus — without this helper a click on a tool does nothing.
/// </summary>
public static class ToolListClicks
{
    /// <summary>
    /// Handles left clicks on the items of <paramref name="list"/>: <paramref name="select"/> receives the clicked item's
    /// data (also when it is already the selected one) and the click is marked as handled. Clicks beside the items are ignored.
    /// </summary>
    public static void Attach(ListBox list, Action<object> select)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(select);
        list.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (ItemAt(list, e.OriginalSource as DependencyObject) is not { } item) return;
            select(item);
            e.Handled = true;
        };
    }

    /// <summary>The data item of the ListBoxItem that contains <paramref name="source"/>, or null.</summary>
    private static object? ItemAt(ListBox list, DependencyObject? source)
    {
        for (var node = source; node is not null && !ReferenceEquals(node, list); node = Parent(node))
        {
            if (node is ListBoxItem container) return list.ItemContainerGenerator.ItemFromContainer(container) is var item && item != DependencyProperty.UnsetValue ? item : null;
        }
        return null;
    }

    private static DependencyObject? Parent(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
}
