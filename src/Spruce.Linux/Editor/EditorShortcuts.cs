using Avalonia.Input;
using System.Collections.Generic;
using System.Linq;

namespace Spruce.Linux.Editor;

/// <summary>An editor command reached by a key combination (see <see cref="EditorShortcuts"/>).</summary>
public enum EditorCommand
{
    Commit,
    Save,
    SaveAs,
    Undo,
    Redo,
    Copy,
    Duplicate,
    BringToFront,
    BringForward,
    SendToBack,
    SendBackward,
    SelectAll,
    FitToWindow,
    ActualSize,
    ZoomIn,
    ZoomOut,
    StepEarlier,
    StepLater,
    ToggleGrid,
}

/// <summary>
/// The editor's key combinations with modifiers (and F12), in one table so a test can check them against Spruce's own
/// global hotkeys: a global hotkey always wins, so an editor shortcut equal to one of them would never arrive.
/// "Speichern unter" is F12 as on Windows, and here also Ctrl+Shift+S: F12 often belongs to a drop-down terminal, and
/// Spruce's global keys use Print on Linux. Modifiers must match exactly.
/// Plain letters, Delete, the arrow keys, Esc and Space are handled directly by <see cref="EditorWindow"/>.
/// </summary>
public static class EditorShortcuts
{
    public static readonly IReadOnlyList<(KeyModifiers Modifiers, Key Key, EditorCommand Command)> All =
    [
        (KeyModifiers.Control, Key.Enter, EditorCommand.Commit),
        (KeyModifiers.Control, Key.S, EditorCommand.Save),
        (KeyModifiers.None, Key.F12, EditorCommand.SaveAs),
        (KeyModifiers.Control | KeyModifiers.Shift, Key.S, EditorCommand.SaveAs),
        (KeyModifiers.Control, Key.Z, EditorCommand.Undo),
        (KeyModifiers.Control | KeyModifiers.Shift, Key.Z, EditorCommand.Redo),
        (KeyModifiers.Control, Key.Y, EditorCommand.Redo),
        (KeyModifiers.Control, Key.C, EditorCommand.Copy),
        (KeyModifiers.Control, Key.D, EditorCommand.Duplicate),
        // [ and ] are awkward on German keyboards, so Ctrl+Page up/down do the same
        (KeyModifiers.Control | KeyModifiers.Shift, Key.PageUp, EditorCommand.BringToFront),
        (KeyModifiers.Control | KeyModifiers.Shift, Key.OemCloseBrackets, EditorCommand.BringToFront),
        (KeyModifiers.Control, Key.PageUp, EditorCommand.BringForward),
        (KeyModifiers.Control, Key.OemCloseBrackets, EditorCommand.BringForward),
        (KeyModifiers.Control | KeyModifiers.Shift, Key.PageDown, EditorCommand.SendToBack),
        (KeyModifiers.Control | KeyModifiers.Shift, Key.OemOpenBrackets, EditorCommand.SendToBack),
        (KeyModifiers.Control, Key.PageDown, EditorCommand.SendBackward),
        (KeyModifiers.Control, Key.OemOpenBrackets, EditorCommand.SendBackward),
        (KeyModifiers.Control, Key.A, EditorCommand.SelectAll),
        (KeyModifiers.Control, Key.D0, EditorCommand.FitToWindow),
        (KeyModifiers.Control, Key.NumPad0, EditorCommand.FitToWindow),
        (KeyModifiers.Control, Key.D1, EditorCommand.ActualSize),
        (KeyModifiers.Control, Key.NumPad1, EditorCommand.ActualSize),
        (KeyModifiers.Control, Key.OemPlus, EditorCommand.ZoomIn),
        (KeyModifiers.Control, Key.Add, EditorCommand.ZoomIn),
        (KeyModifiers.Control, Key.OemMinus, EditorCommand.ZoomOut),
        (KeyModifiers.Control, Key.Subtract, EditorCommand.ZoomOut),
        (KeyModifiers.Control | KeyModifiers.Alt, Key.Up, EditorCommand.StepEarlier),
        (KeyModifiers.Control | KeyModifiers.Alt, Key.Down, EditorCommand.StepLater),
        (KeyModifiers.Control, Key.R, EditorCommand.ToggleGrid),
    ];

    /// <summary>The command for a key with exactly these modifiers held; null when the combination is not an editor shortcut.</summary>
    public static EditorCommand? Find(KeyModifiers modifiers, Key key) =>
        All.Where(s => s.Modifiers == modifiers && s.Key == key).Select(s => (EditorCommand?)s.Command).FirstOrDefault();

    /// <summary>Commands that also work while a text box (text editor, colour or zoom box) has the focus.</summary>
    public static bool WorksWhileTyping(EditorCommand command) => command is EditorCommand.Commit or EditorCommand.Save or EditorCommand.SaveAs;
}
