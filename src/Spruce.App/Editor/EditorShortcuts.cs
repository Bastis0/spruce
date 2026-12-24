using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Spruce.App.Editor;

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
/// global hotkeys: a global hotkey always wins, so an editor shortcut equal to one of them would never arrive (that is why
/// "Speichern unter" is F12 and not Ctrl+Shift+S, the fallback of the quick capture). Modifiers must match exactly.
/// Plain letters, Delete, the arrow keys, Esc and Space are handled directly by <see cref="EditorWindow"/>.
/// </summary>
public static class EditorShortcuts
{
    public static readonly IReadOnlyList<(ModifierKeys Modifiers, Key Key, EditorCommand Command)> All =
    [
        (ModifierKeys.Control, Key.Enter, EditorCommand.Commit),
        (ModifierKeys.Control, Key.S, EditorCommand.Save),
        (ModifierKeys.None, Key.F12, EditorCommand.SaveAs),
        (ModifierKeys.Control, Key.Z, EditorCommand.Undo),
        (ModifierKeys.Control | ModifierKeys.Shift, Key.Z, EditorCommand.Redo),
        (ModifierKeys.Control, Key.Y, EditorCommand.Redo),
        (ModifierKeys.Control, Key.C, EditorCommand.Copy),
        (ModifierKeys.Control, Key.D, EditorCommand.Duplicate),
        // [ and ] are awkward on German keyboards, so Ctrl+Page up/down do the same
        (ModifierKeys.Control | ModifierKeys.Shift, Key.PageUp, EditorCommand.BringToFront),
        (ModifierKeys.Control | ModifierKeys.Shift, Key.OemCloseBrackets, EditorCommand.BringToFront),
        (ModifierKeys.Control, Key.PageUp, EditorCommand.BringForward),
        (ModifierKeys.Control, Key.OemCloseBrackets, EditorCommand.BringForward),
        (ModifierKeys.Control | ModifierKeys.Shift, Key.PageDown, EditorCommand.SendToBack),
        (ModifierKeys.Control | ModifierKeys.Shift, Key.OemOpenBrackets, EditorCommand.SendToBack),
        (ModifierKeys.Control, Key.PageDown, EditorCommand.SendBackward),
        (ModifierKeys.Control, Key.OemOpenBrackets, EditorCommand.SendBackward),
        (ModifierKeys.Control, Key.A, EditorCommand.SelectAll),
        (ModifierKeys.Control, Key.D0, EditorCommand.FitToWindow),
        (ModifierKeys.Control, Key.NumPad0, EditorCommand.FitToWindow),
        (ModifierKeys.Control, Key.D1, EditorCommand.ActualSize),
        (ModifierKeys.Control, Key.NumPad1, EditorCommand.ActualSize),
        (ModifierKeys.Control, Key.OemPlus, EditorCommand.ZoomIn),
        (ModifierKeys.Control, Key.Add, EditorCommand.ZoomIn),
        (ModifierKeys.Control, Key.OemMinus, EditorCommand.ZoomOut),
        (ModifierKeys.Control, Key.Subtract, EditorCommand.ZoomOut),
        (ModifierKeys.Control | ModifierKeys.Alt, Key.Up, EditorCommand.StepEarlier),
        (ModifierKeys.Control | ModifierKeys.Alt, Key.Down, EditorCommand.StepLater),
        (ModifierKeys.Control, Key.R, EditorCommand.ToggleGrid),
    ];

    /// <summary>The command for a key with exactly these modifiers held; null when the combination is not an editor shortcut.</summary>
    public static EditorCommand? Find(ModifierKeys modifiers, Key key) =>
        All.Where(s => s.Modifiers == modifiers && s.Key == key).Select(s => (EditorCommand?)s.Command).FirstOrDefault();

    /// <summary>Commands that also work while a text box (text editor, colour or zoom box) has the focus.</summary>
    public static bool WorksWhileTyping(EditorCommand command) => command is EditorCommand.Commit or EditorCommand.Save or EditorCommand.SaveAs;
}
