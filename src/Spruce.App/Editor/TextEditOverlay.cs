using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Spruce.Core.Annotations;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Editor;

/// <summary>
/// In-place text editing: a WPF TextBox laid over the text or callout box at the current zoom, with the same font, size
/// (scaled), colours and padding. Enter makes a new line; Ctrl+Enter or a click elsewhere commits; Esc cancels. An empty
/// text removes the object. A new object is still inside its creating gesture, so box and text are ONE undo step, and
/// cancelling leaves no trace at all.
/// </summary>
internal sealed class TextEditOverlay
{
    private const double TextPadding = 4;
    private const double CalloutPadding = 10;

    private readonly EditorViewModel vm;
    private readonly CanvasView surface;
    private readonly Canvas host;
    private TextBox? box;
    private string objectId = "";
    private bool isNew;
    private bool closing;
    private double boxFontSize;

    public TextEditOverlay(EditorViewModel vm, CanvasView surface, Canvas host)
    {
        this.vm = vm;
        this.surface = surface;
        this.host = host;
        vm.TextEditRequested += Begin;
        vm.PropertyChanged += OnViewModelPropertyChanged;
        surface.SizeChanged += (_, _) => Reposition();
    }

    public bool IsOpen => box is not null;

    /// <summary>True when the element is the editor itself (a click inside it must not commit).</summary>
    public bool Contains(DependencyObject? element)
    {
        for (var node = element; node is not null; node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
            if (ReferenceEquals(node, box)) return true;
        return false;
    }

    public void Begin(string id, bool newObject)
    {
        Commit();
        var obj = vm.Document.Objects.FirstOrDefault(o => o.Id == id);
        if (obj is not (TextObject or CalloutObject))
        {
            if (newObject) vm.EndGesture();
            return;
        }

        objectId = id;
        isNew = newObject;
        boxFontSize = obj is TextObject t ? t.FontSize : ((CalloutObject)obj).FontSize;
        box = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = false,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalContentAlignment = VerticalAlignment.Top,
            BorderBrush = (Brush)Application.Current.FindResource("AccentBrush"),
            BorderThickness = new Thickness(1),
            Text = obj switch { TextObject x => x.Text, CalloutObject c => c.Text, _ => "" },
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        ApplyLook(obj);
        box.PreviewKeyDown += OnBoxKeyDown;
        box.LostKeyboardFocus += OnBoxLostFocus;
        host.Children.Add(box);
        Reposition();

        var opened = box;
        host.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (box != opened) return;
            opened.Focus();
            Keyboard.Focus(opened);
            if (isNew) opened.CaretIndex = opened.Text.Length;
            else opened.SelectAll();
        }));
    }

    /// <summary>Applies the text and closes the editor (used by clicks elsewhere, Ctrl+Enter, saving).</summary>
    public void Commit() => Close(commit: true);

    /// <summary>Throws the edit away and closes the editor (Esc).</summary>
    public void Cancel() => Close(commit: false);

    private void ApplyLook(AnnotationObject obj)
    {
        if (box is null) return;
        var zoom = vm.ViewScale; // DIPs per image pixel
        var (family, size, padding, background, foreground) = obj switch
        {
            TextObject t => (t.FontFamily, t.FontSize, TextPadding, t.Background ?? "#FFFFFF", t.Color),
            CalloutObject c => ("Segoe UI", c.FontSize, CalloutPadding, c.Fill, c.Color),
            _ => ("Segoe UI", 18.0, TextPadding, "#FFFFFF", "#1C1F1D"),
        };
        box.FontFamily = new FontFamily(family);
        box.FontSize = Math.Max(size * zoom, 1);
        box.Padding = new Thickness(Math.Max(padding * zoom - 1, 0));
        box.Background = ToBrush(background, Brushes.White);
        box.Foreground = ToBrush(foreground, Brushes.Black);
        box.RenderTransform = new RotateTransform(Spruce.Core.Editing.HitTesting.RotationOf(obj));
    }

    private static Brush ToBrush(string hex, Brush fallback)
    {
        try
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    /// <summary>Puts the editor over the object's box at the current zoom and scroll position.</summary>
    private void Reposition()
    {
        if (box is null) return;
        var bounds = CurrentBounds();
        if (bounds is not { } b) return;
        var origin = surface.ToView(new CorePoint(b.X, b.Y));
        Canvas.SetLeft(box, origin.X);
        Canvas.SetTop(box, origin.Y);
        box.Width = Math.Max(b.W * vm.ViewScale, 8);
        box.MinHeight = Math.Max(b.H * vm.ViewScale, 8);
    }

    private Spruce.Core.Geometry.Rect? CurrentBounds() =>
        vm.Document.Objects.FirstOrDefault(o => o.Id == objectId) switch
        {
            TextObject t => t.Bounds,
            CalloutObject c => c.Bounds,
            _ => null,
        };

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (box is null || e.PropertyName != nameof(EditorViewModel.ViewScale)) return;
        // the canvas lays itself out after the zoom changed: look again once that is done
        host.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (box is null) return;
            if (vm.Document.Objects.FirstOrDefault(o => o.Id == objectId) is { } obj) ApplyLook(obj);
            Reposition();
        }));
    }

    private void OnBoxKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (e.Key == Key.Escape)
        {
            Cancel();
            e.Handled = true;
        }
        else if (ctrl && e.Key is Key.Enter or Key.Return)
        {
            Commit();
            e.Handled = true;
        }
    }

    private void OnBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // Focus moving into the editor's own context menu or popups must not close it.
        if (e.NewFocus is DependencyObject target && Contains(target)) return;
        Commit();
    }

    private void Close(bool commit)
    {
        if (box is null || closing) return;
        closing = true;
        try
        {
            var editor = box;
            var text = editor.Text.Replace("\r\n", "\n").Replace('\r', '\n');
            var height = editor.ActualHeight / Math.Max(vm.ViewScale, 1e-6);
            box = null;
            editor.PreviewKeyDown -= OnBoxKeyDown;
            editor.LostKeyboardFocus -= OnBoxLostFocus;
            host.Children.Remove(editor);

            var id = objectId;
            if (!commit) CancelEdit();
            else if (string.IsNullOrWhiteSpace(text)) RemoveEmpty(id);
            else ApplyText(id, text, height);

            surface.Focus();
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Texteingabe konnte nicht übernommen werden", ex);
            vm.StatusMessage = $"Text konnte nicht übernommen werden: {ex.Message}";
            if (isNew) vm.EndGesture();
        }
        finally
        {
            closing = false;
        }
    }

    /// <summary>A new object was only ever part of the creating gesture, so cancelling takes it back completely.</summary>
    private void CancelEdit()
    {
        if (isNew) vm.CancelGesture();
    }

    private void RemoveEmpty(string id)
    {
        if (isNew)
        {
            vm.CancelGesture();
            return;
        }
        vm.Mutate(d => d.Objects.RemoveAll(o => o.Id == id));
    }

    private void ApplyText(string id, string text, double editorHeight)
    {
        var current = vm.Document.Objects.FirstOrDefault(o => o.Id == id);
        var boundsHeight = current switch { TextObject t => t.Bounds.H, CalloutObject c => c.Bounds.H, _ => 0 };
        var grow = editorHeight > boundsHeight + 0.5; // the typed text needs more room than the box has
        var unchanged = current switch { TextObject t => t.Text == text, CalloutObject c => c.Text == text, _ => true };

        if (!unchanged || grow)
        {
            vm.Mutate(d =>
            {
                switch (d.Objects.FirstOrDefault(o => o.Id == id))
                {
                    case TextObject t:
                        t.Text = text;
                        if (grow) t.Bounds = t.Bounds with { H = Math.Ceiling(editorHeight) };
                        break;
                    case CalloutObject c:
                        c.Text = text;
                        if (grow) c.Bounds = c.Bounds with { H = Math.Ceiling(editorHeight) };
                        break;
                }
            });
        }
        if (isNew) vm.EndGesture();
        vm.Select([id]);
    }
}
