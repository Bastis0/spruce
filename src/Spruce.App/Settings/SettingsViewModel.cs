using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;
using System.Windows.Threading;
using Spruce.App.Hotkeys;
using Spruce.App.Workspace;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Settings;

/// <summary>Everything the settings window talks to; real services in the app, fakes in tests and the render check.</summary>
public sealed record SettingsEnvironment(
    PathLayout Layout,
    AppSettings Settings,
    Action Save,
    IHotkeyHost Hotkeys,
    AutostartService Autostart,
    string? ExePath,
    IPrintScreenKey PrintScreenKey,
    Action<string> ActivateWorkspace,
    Action<string> OpenInExplorer,
    string Version,
    Action<Action>? Post = null);

/// <summary>One hotkey line: its label, its value and the inline note (refusal or "taken by another program").</summary>
public sealed class HotkeyRowViewModel(HotkeyAction action) : INotifyPropertyChanged
{
    private Hotkey value;
    private string? refusal;
    private string? status;

    public event PropertyChangedEventHandler? PropertyChanged;

    public HotkeyAction Action { get; } = action;

    public string Label => HotkeyBindings.Label(Action);

    public Hotkey Value
    {
        get => value;
        set
        {
            if (this.value == value) return;
            this.value = value;
            Raise(nameof(Value));
        }
    }

    /// <summary>Why the last recording was refused (e.g. the combination is used by another Spruce action).</summary>
    public string? Refusal
    {
        get => refusal;
        set
        {
            if (refusal == value) return;
            refusal = value;
            Raise(nameof(Refusal));
            Raise(nameof(Note));
        }
    }

    /// <summary>What registration with Windows made of the hotkey: null when fine.</summary>
    public string? Status
    {
        get => status;
        set
        {
            if (status == value) return;
            status = value;
            Raise(nameof(Status));
            Raise(nameof(Note));
        }
    }

    public string? Note => Refusal ?? Status;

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
    private readonly AppSettings settings;
    private readonly DispatcherTimer saveTimer;
    private bool saveDue;
    private bool recording;
    private string newWorkspaceName = "";
    private string? workspaceMessage;
    private string? colorMessage;
    private string? autostartMessage;
    private string? printScreenMessage;
    private string? saveError;
    private bool autostart;
    private bool claimPrintScreen;

    public SettingsViewModel(SettingsEnvironment environment)
    {
        env = environment;
        var dispatcher = Dispatcher.CurrentDispatcher;
        post = environment.Post ?? (action => dispatcher.BeginInvoke(action));
        settings = environment.Settings;

        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        saveTimer.Tick += (_, _) => FlushSettings();

        foreach (var action in Enum.GetValues<HotkeyAction>())
            HotkeyRows.Add(new HotkeyRowViewModel(action) { Value = HotkeyBindings.Get(settings, action) });
        RefreshHotkeyStatus();

        foreach (var (size, label) in ThumbnailLabels)
            ThumbnailChoices.Add(new ThumbnailChoiceViewModel(size, label, settings.ThumbnailSize == size));

        autostart = settings.Autostart;
        claimPrintScreen = ReadClaimPrintScreen();

        CreateWorkspaceCommand = new RelayCommand(_ => CreateWorkspace(), () => CanCreateWorkspace);
        SetThumbnailCommand = new RelayCommand(p => { if (p is ThumbnailSize size) SetThumbnailSize(size); });
        OpenDataFolderCommand = new RelayCommand(_ => Reveal(env.Layout.DataRoot, v => AutostartMessage = v));
        ReloadWorkspaces();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<HotkeyRowViewModel> HotkeyRows { get; } = [];
    public ObservableCollection<WorkspaceRowViewModel> Workspaces { get; } = [];
    public ObservableCollection<ThumbnailChoiceViewModel> ThumbnailChoices { get; } = [];

    public ICommand CreateWorkspaceCommand { get; }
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

    public bool CaptureMouseCursor
    {
        get => settings.CaptureMouseCursor;
        set
        {
            if (settings.CaptureMouseCursor == value) return;
            settings.CaptureMouseCursor = value;
            Raise(nameof(CaptureMouseCursor));
            SaveNow();
        }
    }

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

    /// <summary>
    /// A hotkey box started or ended recording. While recording the global hotkeys are released (otherwise pressing the registered
    /// combination would trigger a capture instead of being recorded); afterwards they are registered afresh.
    /// </summary>
    public void SetRecording(bool isRecording)
    {
        if (recording == isRecording) return;
        recording = isRecording;
        try
        {
            if (isRecording)
            {
                foreach (var row in HotkeyRows) row.Refusal = null;
                env.Hotkeys.Suspend();
            }
            else
            {
                env.Hotkeys.Resume();
                RefreshHotkeyStatus();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Hotkeys konnten nicht angehalten oder wieder aktiviert werden", ex);
        }
    }

    /// <summary>
    /// Applies a recorded hotkey: refused (with the reason as return value and inline note) when another Spruce action uses it,
    /// otherwise stored, saved and registered at once. Returns null on success.
    /// </summary>
    public string? AssignHotkey(HotkeyRowViewModel row, Hotkey hotkey)
    {
        if (HotkeyBindings.FindConflict(settings, row.Action, hotkey) is { } other)
        {
            var reason = $"bereits belegt durch: {HotkeyBindings.Label(other)}";
            row.Refusal = reason;
            return reason;
        }

        if (HotkeyBindings.FindActiveFallbackHolder(env.Hotkeys.Effective, env.Hotkeys.UsedFallback, row.Action, hotkey) is { } holder)
        {
            var reason = $"derzeit als Ersatz belegt durch: {HotkeyBindings.Label(holder)}";
            row.Refusal = reason;
            return reason;
        }

        row.Refusal = null;
        if (row.Value == hotkey) return null;

        HotkeyBindings.Set(settings, row.Action, hotkey);
        row.Value = hotkey;
        SaveNow();
        Reapply();
        if (recording) row.Status = null; // not registered yet: the status follows once SetRecording(false) has re-registered
        return null;
    }

    private void Reapply()
    {
        try
        {
            env.Hotkeys.Reregister(settings);
        }
        catch (Exception ex)
        {
            AppLog.Error("Hotkeys konnten nicht neu registriert werden", ex);
        }
        if (!recording) RefreshHotkeyStatus(); // while recording the hotkeys are released and Effective is stale
    }

    /// <summary>Re-reads which hotkeys Windows actually granted and updates the inline notes.</summary>
    public void RefreshHotkeyStatus()
    {
        foreach (var row in HotkeyRows)
        {
            env.Hotkeys.Effective.TryGetValue(row.Action, out var effective);
            env.Hotkeys.UsedFallback.TryGetValue(row.Action, out var fallback);
            row.Status = HotkeyBindings.StatusText(row.Value, effective, fallback);
        }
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
                name.Equals(settings.ActiveWorkspace, StringComparison.OrdinalIgnoreCase),
                new RelayCommand(_ => ActivateWorkspace(captured)),
                new RelayCommand(_ => Reveal(env.Layout.WorkspaceDir(captured), v => WorkspaceMessage = v))));
        }
        Raise(nameof(NewWorkspaceProblem));
        Raise(nameof(CanCreateWorkspace));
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
                    if (env.ExePath is not { Length: > 0 } exe) throw new InvalidOperationException("Der Pfad der Programmdatei ist unbekannt.");
                    env.Autostart.Enable(exe);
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

    public string? AutostartMessage
    {
        get => autostartMessage;
        private set => Set(ref autostartMessage, value, nameof(AutostartMessage));
    }

    /// <summary>"Druck-Taste für Spruce übernehmen": whether Windows has let go of the Print key.</summary>
    public bool ClaimPrintScreen
    {
        get => claimPrintScreen;
        set
        {
            if (claimPrintScreen == value) return;
            try
            {
                PrintScreenPolicy.ClaimPrintScreen(env.PrintScreenKey, value);
            }
            catch (Exception ex)
            {
                AppLog.Error("Die Windows-Einstellung für die Druck-Taste konnte nicht geändert werden", ex);
                PrintScreenMessage = "Die Windows-Einstellung konnte nicht geändert werden – Details in spruce.log";
                Defer(nameof(ClaimPrintScreen));
                return;
            }
            claimPrintScreen = value;
            Raise(nameof(ClaimPrintScreen));
            Reapply();
            PrintScreenMessage = DescribePrintScreenState();
        }
    }

    public string? PrintScreenMessage
    {
        get => printScreenMessage;
        private set => Set(ref printScreenMessage, value, nameof(PrintScreenMessage));
    }

    private bool ReadClaimPrintScreen()
    {
        try
        {
            return !PrintScreenPolicy.IsPrintScreenTakenByWindows(env.PrintScreenKey);
        }
        catch (Exception ex)
        {
            AppLog.Error("Die Windows-Einstellung für die Druck-Taste konnte nicht gelesen werden", ex);
            return false;
        }
    }

    private string DescribePrintScreenState()
    {
        if (!claimPrintScreen) return "Die Druck-Taste gehört wieder Windows.";
        var users = HotkeyRows.Where(r => !r.Value.IsNone && r.Value.VirtualKey == 0x2C).ToList();
        if (users.Count == 0) return "Windows hat die Taste freigegeben; keine Tastenkombination in Spruce nutzt sie.";
        return users.All(r => r.Status is null)
            ? "Die Druck-Taste ist jetzt für Spruce registriert."
            : "Windows hält die Taste noch fest; solange gilt die Ersatzkombination.";
    }

    // ---- shared ------------------------------------------------------------------------------------------

    private void Reveal(string path, Action<string?> report)
    {
        try
        {
            env.OpenInExplorer(path);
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
            env.Save();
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
