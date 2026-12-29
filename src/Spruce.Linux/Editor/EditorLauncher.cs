namespace Spruce.Linux.Editor;

/// <summary>Seams between the rest of the app and the editor window.</summary>
public static class EditorLauncher
{
    /// <summary>Short error note, for problems that have no window to be shown in. Set at startup.</summary>
    public static Action<string>? Notify;

    /// <summary>"Farbe vom Bildschirm aufnehmen". Set at startup.</summary>
    public static Action? PickScreenColor;
}
