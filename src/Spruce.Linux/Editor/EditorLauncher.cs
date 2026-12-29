using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Editor.Tools;

namespace Spruce.Linux.Editor;

/// <summary>Seams between the rest of the app and the editor window.</summary>
public static class EditorLauncher
{
    /// <summary>Short error note, for problems that have no window to be shown in. Set at startup.</summary>
    public static Action<string>? Notify;

    /// <summary>"Farbe vom Bildschirm aufnehmen". Set at startup.</summary>
    public static Action? PickScreenColor;
}

/// <summary>Opens the editor windows of the running program.</summary>
public sealed class EditorWindows(PathLayout layout, SharedSettings shared, IClipboardTarget clipboard)
{
    public OpenEditors Open { get; } = new();

    /// <summary><paramref name="note"/> goes to the status line of a newly opened window. Never throws.</summary>
    public void Show(string workspace, string id, string? note = null)
    {
        try
        {
            EditorWindow? made = null;
            Open.Open(workspace, id, () =>
            {
                var defaults = SessionDefaults.Get(shared.Current, shared.Save, layout.ToolDefaultsFile);
                var viewModel = EditorViewModel.Load(layout, workspace, id, defaults, clipboard);
                if (note is not null && !viewModel.IsReadOnly) viewModel.StatusMessage = note; // a read-only reason keeps its place
                return made = new EditorWindow(viewModel, shared);
            });
            if (made is null) return;
            made.Show();
            made.Activate();
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor konnte {id} nicht öffnen", ex);
            EditorLauncher.Notify?.Invoke("Der Editor konnte nicht geöffnet werden – Details in spruce.log");
        }
    }
}
