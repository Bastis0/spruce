using Spruce.Linux.Platform;
using Avalonia.Input;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Avalonia.Threading;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Workspace;

namespace Spruce.Linux.Settings;

/// <param name="ProgramPath">The AppImage, or null when not running from one.</param>
/// <param name="OpenFolder">Opens a folder in the file manager.</param>
/// <param name="Post">Runs something after the current binding update; tests run it at once.</param>
public sealed record SettingsEnvironment(
    PathLayout Layout,
    SharedSettings Shared,
    IGlobalKeys Hotkeys,
    AutostartService Autostart,
    string? ProgramPath,
    Action<string> ActivateWorkspace,
    Action<string> OpenFolder,
    string Version,
    Action<Action>? Post = null);

public sealed class HotkeyRowViewModel(HotkeyAction action, Action<HotkeyRowViewModel> record) : INotifyPropertyChanged
{
    private string key = "";
    private bool isRecording, canEdit;

    public event PropertyChangedEventHandler? PropertyChanged;

    public HotkeyAction Action { get; } = action;

    public string Label => HotkeyBindings.Label(Action);

    /// <summary>The key in force, as the desktop names it.</summary>
    public string Key
    {
        get => key;
        set
        {
            if (key == value) return;
            key = value;
            Raise(nameof(Key));
            Raise(nameof(Shown));
        }
    }

    public ICommand RecordCommand => field ??= new RelayCommand(_ => record(this));

    /// <summary>The field waits for a key press.</summary>
    public bool IsRecording
    {
        get => isRecording;
        set
        {
            isRecording = value;
            Raise(nameof(Shown));
        }
    }

    public bool CanEdit
    {
        get => canEdit;
        set
        {
            canEdit = value;
            Raise(nameof(CanEdit));
            Raise(nameof(ReadOnly));
        }
    }

    public bool ReadOnly => !CanEdit;

    public string Shown => IsRecording ? "Taste drücken …" : Key;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class WorkspaceRowViewModel(string name, bool isActive, ICommand activate, ICommand reveal)
{
    public string Name { get; } = name;

    public bool IsActive { get; } = isActive;

    public bool CanActivate => !IsActive;

    public ICommand ActivateCommand { get; } = activate;

    public ICommand RevealCommand { get; } = reveal;
}

public sealed class ThumbnailChoiceViewModel(ThumbnailSize size, string label, bool isActive) : INotifyPropertyChanged
{
    private bool isActive = isActive;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ThumbnailSize Size { get; } = size;

    public string Label { get; } = label;

    public bool IsActive
    {
        get => isActive;
        set
        {
            if (isActive == value) return;
            isActive = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive)));
        }
    }
}

/// <summary>
/// State and commands of the settings window. Every change is applied at once and saved (sliders debounced); failures go to the log and
/// to an inline message, never to a dialog.
/// </summary>
public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private static readonly Regex HexColor = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    private static readonly (ThumbnailSize Size, string Label)[] ThumbnailLabels =
    [
        (ThumbnailSize.Small, "Klein"),
        (ThumbnailSize.Medium, "Mittel"),
        (ThumbnailSize.Large, "Groß"),
        (ThumbnailSize.ExtraLarge, "Sehr groß"),
    ];

    private readonly SettingsEnvironment env;
    private readonly Action<Action> post;
    private readonly RelayCommand setUp;
    private readonly RelayCommand remove;
    private readonly RelayCommand create;
    private bool changingKeys;
    private readonly DispatcherTimer saveTimer;
    private bool saveDue;
    private string newWorkspaceName = "";
    private string? workspaceMessage;
    private string? colorMessage;
    private string? autostartMessage;
    private string? saveError;
    private bool autostart;

    public SettingsViewModel(SettingsEnvironment environment)
    {
        env = environment;
        post = environment.Post ?? (action => Dispatcher.UIThread.Post(action));

        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        saveTimer.Tick += (_, _) => FlushSettings();

        foreach (var action in Enum.GetValues<HotkeyAction>().Where(a => a != HotkeyAction.CaptureActiveWindow))
            HotkeyRows.Add(new HotkeyRowViewModel(action, BeginRecording));
        setUp = new RelayCommand(_ => _ = SetUpKeysAsync(), () => !changingKeys && env.Hotkeys.CanSetUp);
        remove = new RelayCommand(_ => _ = RemoveKeysAsync(), () => !changingKeys && env.Hotkeys.Installed);
        RefreshHotkeys();

        foreach (var (size, label) in ThumbnailLabels)
            ThumbnailChoices.Add(new ThumbnailChoiceViewModel(size, label, settings.ThumbnailSize == size));

        autostart = ReadAutostart();

        create = new RelayCommand(_ => CreateWorkspace(), () => CanCreateWorkspace);
        SetThumbnailCommand = new RelayCommand(p => { if (p is ThumbnailSize size) SetThumbnailSize(size); });
        OpenDataFolderCommand = new RelayCommand(_ => Reveal(env.Layout.DataRoot, v => AutostartMessage = v));
        ReloadWorkspaces();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<HotkeyRowViewModel> HotkeyRows { get; } = [];
    public ObservableCollection<WorkspaceRowViewModel> Workspaces { get; } = [];
    public ObservableCollection<ThumbnailChoiceViewModel> ThumbnailChoices { get; } = [];

    private AppSettings settings => env.Shared.Current;

    public ICommand CreateWorkspaceCommand => create;
    public ICommand SetUpCommand => setUp;
    public ICommand RemoveCommand => remove;
    public ICommand SetThumbnailCommand { get; }
    public ICommand OpenDataFolderCommand { get; }

    public WorkspaceWindowBounds? SavedBounds => settings.SettingsWindowBounds;

    public void RememberWindowBounds(WorkspaceWindowBounds bounds)
    {
        settings.SettingsWindowBounds = bounds;
        SaveNow();
    }

    public string DataFolder => env.Layout.DataRoot;

    public string VersionText => $"Version {env.Version}";

    /// <summary>Set when settings.json could not be written; shown at the bottom of the window.</summary>
    public string? SaveError
    {
        get => saveError;
        private set => Set(ref saveError, value, nameof(SaveError));
    }

    // ---- Aufnahme ----------------------------------------------------------------------------------------

    public int CaptureDelaySeconds
    {
        get => settings.CaptureDelaySeconds;
        set
        {
            var v = Math.Clamp(value, 0, 30);
            if (settings.CaptureDelaySeconds == v) return;
            settings.CaptureDelaySeconds = v;
            Raise(nameof(CaptureDelaySeconds));
            Raise(nameof(CaptureDelayText));
            SaveSoon();
        }
    }

    public string CaptureDelayText => $"{CaptureDelaySeconds} s";

    public async Task RefreshKeysAsync()
    {
        try { await env.Hotkeys.RefreshAsync(); }
        catch (Exception ex) { AppLog.Error("Globale Tasten lesen", ex); }
        RefreshHotkeys();
    }

    public Task SetUpKeysAsync() => ChangeKeys(env.Hotkeys.SetUpAsync);

    public Task RemoveKeysAsync() => ChangeKeys(env.Hotkeys.RemoveAsync);

    private async Task ChangeKeys(Func<Task> change)
    {
        if (changingKeys) return;
        CancelRecording();
        changingKeys = true;
        RaiseKeyCommands();
        try { await change(); }
        catch (Exception ex) { AppLog.Error("Globale Tasten", ex); }
        finally
        {
            changingKeys = false;
            RefreshHotkeys();
        }
    }

    // ---- one key, set here ----------------------------------------------------------------------------

    private HotkeyRowViewModel? recording;
    private string? keyMessage;

    public bool IsRecording => recording is not null;

    public bool CanEditKeys => env.Hotkeys.CanEdit;

    public string KeysHint => CanEditKeys
        ? "Zum Ändern auf das Feld klicken und die Tasten drücken. Esc bricht ab, Entf entfernt die Taste. Tasten, die ein anderes Programm belegt, kommen hier nicht an."
        : "Die Tasten vergibt das System. „Einrichten“ öffnet zum Ändern sein Fenster dafür (auch in den Systemeinstellungen unter „Kurzbefehle“ bei Spruce).";

    public string? KeyMessage
    {
        get => keyMessage;
        private set
        {
            keyMessage = value;
            Raise(nameof(KeyMessage));
        }
    }

    private void BeginRecording(HotkeyRowViewModel row)
    {
        CancelRecording();
        KeyMessage = null;
        if (changingKeys || !CanEditKeys) return;
        recording = row;
        row.IsRecording = true;
        env.Hotkeys.Record(key => post(() => _ = AssignAsync(key)));
    }

    public void CancelRecording()
    {
        if (recording is not { } row) return;
        recording = null;
        row.IsRecording = false;
        env.Hotkeys.Record(null);
        KeyMessage = null;
    }

    /// <summary>A key press while a field waits.</summary>
    public async Task KeyPressedAsync(Key key, KeyModifiers modifiers)
    {
        if (recording is null || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.None) return;
        if (modifiers == KeyModifiers.None && key == Key.Escape) CancelRecording();
        else if (modifiers == KeyModifiers.None && key == Key.Delete) await AssignAsync(0);
        else if (QtKeys.From(key, modifiers) is { } code) await AssignAsync(code);
        else KeyMessage = "Diese Taste geht nicht. Buchstaben und Ziffern brauchen Strg, Alt oder die Windows-Taste, Ziffern ohne Umschalt.";
    }

    private async Task AssignAsync(int key)
    {
        if (recording is not { } row) return;
        CancelRecording();
        try { KeyMessage = await env.Hotkeys.AssignAsync(row.Action, key); }
        catch (Exception ex)
        {
            AppLog.Error("Globale Taste setzen", ex);
            KeyMessage = "Die Taste konnte nicht gesetzt werden – Details in spruce.log";
        }
        RefreshHotkeys();
    }

    /// <summary>Re-reads what the desktop reports for each action.</summary>
    public void RefreshHotkeys()
    {
        foreach (var row in HotkeyRows)
            row.Key = env.Hotkeys.TriggerOf(row.Action) switch
            {
                null => "nicht eingerichtet",
                "" => "keine Taste vergeben",
                var key => key,
            };
        foreach (var row in HotkeyRows) row.CanEdit = CanEditKeys && env.Hotkeys.TriggerOf(row.Action) is not null;
        Raise(nameof(CanEditKeys));
        Raise(nameof(KeysHint));
        RaiseKeyCommands();
    }

    private void RaiseKeyCommands()
    {
        setUp.RaiseCanExecuteChanged();
        remove.RaiseCanExecuteChanged();
    }

    // ---- Arbeitsbereiche ---------------------------------------------------------------------------------

    public string NewWorkspaceName
    {
        get => newWorkspaceName;
        set
        {
            if (newWorkspaceName == value) return;
            newWorkspaceName = value;
            WorkspaceMessage = null;
            Raise(nameof(NewWorkspaceName));
            Raise(nameof(NewWorkspaceProblem));
            Raise(nameof(CanCreateWorkspace));
            create.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Why the typed name cannot be used (German); null for an empty field or a usable name.</summary>
    public string? NewWorkspaceProblem
    {
        get
        {
            var name = newWorkspaceName.Trim();
            if (name.Length == 0) return null;
            return WorkspaceRegistry.NameProblem(name)
                ?? (Workspaces.Any(w => w.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ? "Diesen Arbeitsbereich gibt es schon." : null);
        }
    }

    public bool CanCreateWorkspace => newWorkspaceName.Trim().Length > 0 && NewWorkspaceProblem is null;

    /// <summary>Result of the last workspace action ("angelegt", "aktiv", or what went wrong).</summary>
    public string? WorkspaceMessage
    {
        get => workspaceMessage;
        private set => Set(ref workspaceMessage, value, nameof(WorkspaceMessage));
    }

    public void ReloadWorkspaces()
    {
        List<string> names;
        try
        {
            names = WorkspaceRegistry.List(env.Layout).Where(n => !n.StartsWith('.')).ToList();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Arbeitsbereiche konnten nicht gelesen werden", ex);
            WorkspaceMessage = "Arbeitsbereiche konnten nicht gelesen werden – Details in spruce.log";
            return;
        }

        Workspaces.Clear();
        foreach (var name in names)
        {
            var captured = name;
            Workspaces.Add(new WorkspaceRowViewModel(
                name,
                name == settings.ActiveWorkspace,
                new RelayCommand(_ => ActivateWorkspace(captured)),
                new RelayCommand(_ => Reveal(env.Layout.WorkspaceDir(captured), v => WorkspaceMessage = v))));
        }
        Raise(nameof(NewWorkspaceProblem));
        Raise(nameof(CanCreateWorkspace));
        create.RaiseCanExecuteChanged();
    }

    private void CreateWorkspace()
    {
        var name = newWorkspaceName.Trim();
        if (NewWorkspaceProblem is not null || name.Length == 0) return;
        try
        {
            WorkspaceRegistry.Create(env.Layout, name);
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or UnauthorizedAccessException)
        {
            AppLog.Error($"Arbeitsbereich \"{name}\" konnte nicht angelegt werden", ex);
            WorkspaceMessage = "Der Arbeitsbereich konnte nicht angelegt werden – Details in spruce.log";
            return;
        }

        newWorkspaceName = "";
        Raise(nameof(NewWorkspaceName));
        ReloadWorkspaces();
        WorkspaceMessage = $"„{name}“ ist angelegt. Mit „Aktivieren“ wird er benutzt.";
    }

    private void ActivateWorkspace(string name)
    {
        try
        {
            env.ActivateWorkspace(name);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Arbeitsbereich \"{name}\" konnte nicht aktiviert werden", ex);
            WorkspaceMessage = "Der Arbeitsbereich konnte nicht aktiviert werden – Details in spruce.log";
            return;
        }
        ReloadWorkspaces();
        WorkspaceMessage = $"„{name}“ ist jetzt der aktive Arbeitsbereich.";
    }

    // ---- Darstellung -------------------------------------------------------------------------------------

    public string DefaultColor
    {
        get => settings.DefaultAnnotationColor;
        set
        {
            var color = NormalizeColor(value);
            if (color is null)
            {
                ColorMessage = "Farbe bitte als #RRGGBB angeben.";
                Defer(nameof(DefaultColor)); // puts the old value back into the box
                return;
            }
            ColorMessage = null;
            if (settings.DefaultAnnotationColor.Equals(color, StringComparison.OrdinalIgnoreCase)) return;
            settings.DefaultAnnotationColor = color;
            Raise(nameof(DefaultColor));
            SaveSoon();
            SettingsEvents.RaiseAnnotationDefaultsChanged();
        }
    }

    public string? ColorMessage
    {
        get => colorMessage;
        private set => Set(ref colorMessage, value, nameof(ColorMessage));
    }

    public int DefaultStrokeWidth
    {
        get => settings.DefaultStrokeWidth;
        set
        {
            var v = Math.Clamp(value, 1, 40);
            if (settings.DefaultStrokeWidth == v) return;
            settings.DefaultStrokeWidth = v;
            Raise(nameof(DefaultStrokeWidth));
            Raise(nameof(DefaultStrokeWidthText));
            SaveSoon();
            SettingsEvents.RaiseAnnotationDefaultsChanged();
        }
    }

    public string DefaultStrokeWidthText => $"{DefaultStrokeWidth} px";

    private void SetThumbnailSize(ThumbnailSize size)
    {
        var pixels = WorkspaceViewModel.PixelsOf(size);
        if (settings.ThumbnailSize == size && settings.ThumbnailPixels == pixels) return;
        settings.ThumbnailSize = size;
        settings.ThumbnailPixels = pixels;
        foreach (var choice in ThumbnailChoices) choice.IsActive = choice.Size == size;
        SaveSoon();
        SettingsEvents.RaiseThumbnailSizeChanged();
    }

    /// <summary>Accepts "#1f5c3a" and "1F5C3A"; returns "#1F5C3A", or null when it is no colour.</summary>
    internal static string? NormalizeColor(string? text)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 6) value = "#" + value;
        return HexColor.IsMatch(value) ? value.ToUpperInvariant() : null;
    }

    // ---- System ------------------------------------------------------------------------------------------

    public bool Autostart
    {
        get => autostart;
        set
        {
            if (autostart == value) return;
            try
            {
                if (value)
                {
                    if (env.ProgramPath is not { Length: > 0 } program) throw new InvalidOperationException("Der Pfad des AppImage ist unbekannt.");
                    env.Autostart.Enable(program);
                }
                else
                {
                    env.Autostart.Disable();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Autostart konnte nicht geändert werden", ex);
                AutostartMessage = "Autostart konnte nicht geändert werden – Details in spruce.log";
                Defer(nameof(Autostart)); // puts the checkbox back
                return;
            }
            autostart = value;
            settings.Autostart = value;
            AutostartMessage = null;
            Raise(nameof(Autostart));
            SaveNow();
        }
    }

    /// <summary>What the desktop will really do, not what was last ticked: it can be switched off in the system settings.</summary>
    private bool ReadAutostart()
    {
        try { return env.ProgramPath is { } program && env.Autostart.IsEnabled(program); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Autostart konnte nicht gelesen werden", ex);
            return false;
        }
    }

    public string? AutostartMessage
    {
        get => autostartMessage;
        private set => Set(ref autostartMessage, value, nameof(AutostartMessage));
    }

    // ---- shared ------------------------------------------------------------------------------------------

    private void Reveal(string path, Action<string?> report)
    {
        try
        {
            env.OpenFolder(path);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Ordner konnte nicht geöffnet werden: {path}", ex);
            report("Der Ordner konnte nicht geöffnet werden – Details in spruce.log");
        }
    }

    private void SaveNow()
    {
        saveDue = true;
        FlushSettings();
    }

    private void SaveSoon()
    {
        saveDue = true;
        saveTimer.Stop();
        saveTimer.Start();
    }

    /// <summary>Writes pending changes now (window closing).</summary>
    public void FlushSettings()
    {
        saveTimer.Stop();
        if (!saveDue) return;
        saveDue = false;
        try
        {
            env.Shared.Save();
            SaveError = null;
        }
        catch (Exception ex)
        {
            AppLog.Error("Einstellungen konnten nicht gespeichert werden", ex);
            SaveError = "Die Einstellungen konnten nicht gespeichert werden – Details in spruce.log";
        }
    }

    private void Set<T>(ref T field, T value, string name)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    /// <summary>
    /// Corrective notification for a setter that refused its value. Raised inside the binding's own update WPF often ignores it
    /// (the checkbox stays wrong), so it is posted to run afterwards.
    /// </summary>
    private void Defer(string name) => post(() => Raise(name));

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
