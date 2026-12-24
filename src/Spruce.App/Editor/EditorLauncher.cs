using System;

namespace Spruce.App.Editor;

/// <summary>Seams between the rest of the app and the editor window.</summary>
public static class EditorLauncher
{
    /// <summary>
    /// Opens the editor for (workspace name, capture id, optional note for the status line, e.g. "clipboard unavailable").
    /// Set to <c>EditorWindow.Open</c> at startup.
    /// </summary>
    public static Action<string, string, string?>? Open;

    /// <summary>True while an editor window shows (workspace name, capture id); the workspace window then refuses delete and rename. Set at startup.</summary>
    public static Func<string, string, bool>? IsOpen;

    /// <summary>Short error note next to the tray (<see cref="Tray.ToastNotifier.ShowError"/>), for problems that have no window to be shown in. Set at startup.</summary>
    public static Action<string>? Notify;

    /// <summary>"Farbe vom Bildschirm aufnehmen": runs the full-screen colour picker (colour to the clipboard, note next to the tray). Set at startup.</summary>
    public static Action? PickScreenColor;
}
