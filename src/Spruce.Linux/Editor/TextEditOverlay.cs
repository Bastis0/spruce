using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spruce.Core.Annotations;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.Linux.Editor;

/// <summary>
/// In-place text editing: a TextBox laid over the text or callout box at the current zoom, with the same font, size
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
    public bool Contains(object? element) =>
        box is not null && element is Visual visual && (ReferenceEquals(visual, box) || box.IsVisualAncestorOf(visual));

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
        box = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top,
            BorderThickness = new Thickness(1),
            CornerRadius = default,
            MinWidth = 0,
            Text = obj switch { TextObject x => x.Text, CalloutObject c => c.Text, _ => "" },
            RenderTransformOrigin = RelativePoint.Center,
        };
        ApplyLook(obj);
        box.AddHandler(InputElement.KeyDownEvent, OnBoxKeyDown, RoutingStrategies.Tunnel);
        box.LostFocus += OnBoxLostFocus;
        host.Children.Add(box);
        Reposition();

        var opened = box;
        Dispatcher.CurrentDispatcher.Post(() =>
        {
            if (box != opened) return;
            opened.Focus();
            if (isNew) opened.CaretIndex = opened.Text?.Length ?? 0;
            else opened.SelectAll();
        }, DispatcherPriority.Input);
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
        box.FontFamily = new FontFamily(FontSetup.UiFamily(family));
        box.FontSize = Math.Max(size * zoom, 1);
        box.Padding = new Thickness(Math.Max(padding * zoom - 1, 0));
        var back = ToBrush(background, Brushes.White);
        var front = ToBrush(foreground, Brushes.Black);
        box.Background = back;
        box.Foreground = front;
        box.CaretBrush = front;
        box.SelectionBrush = new SolidColorBrush(Color.Parse("#1F5C3A"));
        box.SelectionForegroundBrush = Brushes.White;
        // the theme repaints a box under the pointer or with the focus: keep the object's own colours
        var accent = new SolidColorBrush(Color.Parse("#1F5C3A"));
        foreach (var (key, value) in new (string, object)[]
        {
            ("TextControlBackgroundFocused", back), ("TextControlBackgroundPointerOver", back),
            ("TextControlForegroundFocused", front), ("TextControlForegroundPointerOver", front),
            ("TextControlBorderBrush", accent), ("TextControlBorderBrushFocused", accent), ("TextControlBorderBrushPointerOver", accent),
            ("TextControlBorderThemeThicknessFocused", new Thickness(1)),
        })
            box.Resources[key] = value;
        box.RenderTransform = new RotateTransform(Spruce.Core.Editing.HitTesting.RotationOf(obj));
    }

    private static IBrush ToBrush(string hex, IBrush fallback) => Color.TryParse(hex, out var color) ? new SolidColorBrush(color) : fallback;

    /// <summary>Puts the editor over the object's box at the current zoom and scroll position.</summary>
    private void Reposition()
    {
        if (box is null || CurrentBounds() is not { } b) return;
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
        Dispatcher.CurrentDispatcher.Post(() =>
        {
            if (box is null) return;
            if (vm.Document.Objects.FirstOrDefault(o => o.Id == objectId) is { } obj) ApplyLook(obj);
            Reposition();
        }, DispatcherPriority.Loaded);
    }

    private void OnBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Cancel();
            e.Handled = true;
        }
        else if ((e.KeyModifiers & KeyModifiers.Control) != 0 && e.Key == Key.Enter)
        {
            Commit();
            e.Handled = true;
        }
    }

    private void OnBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (box?.ContextFlyout is { IsOpen: true }) return; // the box's own context menu must not close it
        Commit();
    }

    private void Close(bool commit)
    {
        if (box is null || closing) return;
        closing = true;
        try
        {
            var editor = box;
            var text = (editor.Text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            var height = editor.Bounds.Height / Math.Max(vm.ViewScale, 1e-6);
            box = null;
            editor.LostFocus -= OnBoxLostFocus;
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
