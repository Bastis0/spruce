using Avalonia.Input;

namespace Spruce.Linux.Editor;

/// <summary>What the key handling needs from the editor window.</summary>
public interface IEditorView
{
    bool IsToolGestureActive { get; }
    bool SpaceHeld { get; set; }

    /// <summary>The in-place text editor of a text or callout box is open.</summary>
    bool IsTextEditing { get; }

    /// <summary>True when a drag in progress was abandoned.</summary>
    bool CancelToolGesture();

    void Run(EditorCommand command);

    /// <summary>Esc outside of a crop frame or the colour picker: one step back at a time.</summary>
    void Escape();
}

/// <summary>Which key does what in the editor; as the key handler of the Windows window.</summary>
public static class EditorKeys
{
    /// <summary><paramref name="typing"/>: the key is meant for a text box. Returns true when it was used.</summary>
    public static bool Handle(EditorViewModel vm, IEditorView view, Key key, KeyModifiers modifiers, bool typing)
    {
        var ctrl = (modifiers & KeyModifiers.Control) != 0;
        var shift = (modifiers & KeyModifiers.Shift) != 0;
        var command = EditorShortcuts.Find(modifiers, key);

        // these work even while a text box has the focus
        if (command is { } early && EditorShortcuts.WorksWhileTyping(early))
        {
            if (early == EditorCommand.Commit && view.IsTextEditing) return false; // Ctrl+Enter finishes the text, it does not close the editor
            view.Run(early);
            return true;
        }
        if (typing) return false;

        // crop frame / colour picker: Enter, Esc and the arrow keys belong to the mode; plain keys must not switch tools meanwhile
        if (!ctrl && key != Key.Space && vm.CanvasMode is { } mode)
        {
            mode.OnKeyDown(key, modifiers);
            return true;
        }

        if (command is { } other)
        {
            view.Run(other);
            return true;
        }
        if (ctrl) return false; // any other Ctrl combination is not the editor's

        switch (key)
        {
            case Key.Delete:
                vm.DeleteSelection();
                return true;
            case Key.Left or Key.Right or Key.Up or Key.Down when vm.SelectedIds.Count > 0:
                var step = shift ? 10 : 1;
                vm.Nudge(key == Key.Left ? -step : key == Key.Right ? step : 0, key == Key.Up ? -step : key == Key.Down ? step : 0);
                return true;
            case Key.Escape:
                view.Escape();
                return true;
            case Key.Space:
                view.SpaceHeld = true;
                return true;
            default:
                return TryLetter(vm, view, key, modifiers);
        }
    }

    /// <summary>Single letters pick a tool (V, A, ...) or an image operation, but never mid-gesture or with Alt held.</summary>
    private static bool TryLetter(EditorViewModel vm, IEditorView view, Key key, KeyModifiers modifiers)
    {
        if (view.IsToolGestureActive || (modifiers & KeyModifiers.Alt) != 0) return false;
        if (vm.Tools.FirstOrDefault(t => t.Shortcut == key) is { } tool)
        {
            vm.ActiveTool = tool;
            return true;
        }
        switch (key)
        {
            case Key.C:
                vm.BeginCrop();
                return true;
            case Key.G:
                vm.EffectsPanel.IsOpen = !vm.EffectsPanel.IsOpen;
                return true;
            case Key.I when !vm.IsReadOnly:
                vm.PickColorCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }
}
