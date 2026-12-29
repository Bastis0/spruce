using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Threading;
using SkiaSharp;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;

namespace Spruce.Linux.Workspace;

/// <summary>What the workspace needs from the rest of the program.</summary>
/// <param name="Edit">Opens the editor for (workspace, id).</param>
/// <param name="IsOpen">True while an editor shows (workspace, id).</param>
/// <param name="Reveal">Shows a file in the file manager, or the folder when the file is null.</param>
public sealed record WorkspaceActions(Action<string, string> Edit, Func<string, string, bool> IsOpen, Action<string?, string> Reveal);

/// <summary>State and commands of the workspace window. UI-thread object; file work runs on background tasks.</summary>
public sealed class WorkspaceViewModel : INotifyPropertyChanged
{
    public const int MinPixels = 60;
    public const int MaxPixels = 400;

    internal static readonly (ThumbnailSize Size, int Pixels)[] Presets =
    [
        (ThumbnailSize.Small, 80),
        (ThumbnailSize.Medium, 160),
        (ThumbnailSize.Large, 260),
        (ThumbnailSize.ExtraLarge, 400),
    ];

    private readonly PathLayout layout;
    private readonly SharedSettings shared;
    private readonly Action<string> switchWorkspace;
    private readonly IFileRemover remover;
    private readonly IClipboardTarget clipboard;
    private readonly WorkspaceActions actions;
    private readonly RelayCommand[] selectionCommands;
    private readonly Dictionary<string, CaptureViewModel> known = new(StringComparer.Ordinal);
    private readonly DispatcherTimer saveTimer;
    private readonly DispatcherTimer searchTimer;
    private readonly DispatcherTimer messageTimer;
    private WorkspaceStore store;
    private string workspaceName;
    private IReadOnlyList<CaptureItem> all = [];
    private readonly DeleteConfirmation deleteConfirmation = new(StringComparer.Ordinal); // "a" and "A" are two files here
    private int refreshVersion;
    private bool orphanCleanupDue = true; // once when the window opens and after each workspace switch, not on every refresh
    private bool saveDue;
    private int thumbnailPixels;
    private string searchText = "";
    private string? message;

    private AppSettings settings => shared.Current;

    /// <param name="remover">What deleting does with the files: the app passes the trash. Required, because Core's default deletes for good.</param>
    public WorkspaceViewModel(PathLayout layout, SharedSettings shared, string workspace, Action<string> switchWorkspace,
        IFileRemover remover, IClipboardTarget clipboard, WorkspaceActions actions)
    {
        this.layout = layout;
        this.shared = shared;
        this.switchWorkspace = switchWorkspace;
        this.remover = remover;
        this.clipboard = clipboard;
        this.actions = actions;
        workspaceName = workspace;
        store = new WorkspaceStore(layout, workspace, remover);
        thumbnailPixels = Math.Clamp(settings.ThumbnailPixels, MinPixels, MaxPixels);

        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        saveTimer.Tick += (_, _) => FlushSettings();
        searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        searchTimer.Tick += (_, _) => ApplyFilterNow();
        messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        messageTimer.Tick += (_, _) => ShowMessage(null);

        var edit = new RelayCommand(_ => Edit(), HasSelection);
        var copy = new RelayCommand(_ => _ = CopyAsync(), HasSelection);
        var rename = new RelayCommand(_ => BeginRename(), () => SelectedItems().Count == 1);
        var duplicate = new RelayCommand(_ => _ = DuplicateAsync(), HasSelection);
        var delete = new RelayCommand(_ => AskDelete(), HasSelection);
        selectionCommands = [edit, copy, rename, duplicate, delete];
        (EditCommand, CopyCommand, RenameCommand, DuplicateCommand, DeleteCommand) = (edit, copy, rename, duplicate, delete);
        RevealCommand = new RelayCommand(_ => Reveal());
        NewCaptureCommand = new RelayCommand(p => NewCapture(p as string));
        ConfirmDeleteCommand = new RelayCommand(_ => _ = ConfirmDeleteAsync());
        CancelDeleteCommand = new RelayCommand(_ => CancelDelete());
        SetPresetCommand = new RelayCommand(p => { if (p is ThumbnailSize size) ThumbnailPixels = Presets.First(x => x.Size == size).Pixels; });
        RefreshCommand = new RelayCommand(_ => _ = RefreshAsync());
        ReloadWorkspaceList();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The window must hide itself (so it is not in the picture) before this capture starts.</summary>
    public event Action<CaptureSource, bool>? CaptureRequested;

    /// <summary>The list was re-read and the tiles are in line with it (the window then re-checks which thumbnails are due).</summary>
    public event Action? Refreshed;

    /// <summary>A tile now shows its name box (the window puts the caret there).</summary>
    public event Action? RenameStarted;

    public ObservableCollection<CaptureViewModel> Items { get; } = [];
    public ObservableCollection<string> Workspaces { get; } = [];

    public ICommand EditCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand RevealCommand { get; }
    public ICommand NewCaptureCommand { get; }
    public ICommand ConfirmDeleteCommand { get; }
    public ICommand CancelDeleteCommand { get; }
    public ICommand SetPresetCommand { get; }
    public ICommand RefreshCommand { get; }

    public string WorkspaceName => workspaceName;

    public WorkspaceWindowBounds? SavedBounds => settings.WorkspaceWindowBounds;

    public void RememberWindowBounds(WorkspaceWindowBounds bounds)
    {
        settings.WorkspaceWindowBounds = bounds;
        saveDue = true;
        FlushSettings();
    }
    public bool ShowWorkspaceSelector => Workspaces.Count > 1;

    public string SelectedWorkspace
    {
        get => workspaceName;
        set
        {
            if (string.IsNullOrEmpty(value) || value == workspaceName) return;
            SwitchWorkspace(value);
        }
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (searchText == value) return;
            searchText = value;
            Raise(nameof(SearchText));
            searchTimer.Stop();
            searchTimer.Start();
        }
    }

    public int ThumbnailPixels
    {
        get => thumbnailPixels;
        set
        {
            var v = Math.Clamp(value, MinPixels, MaxPixels);
            if (v == thumbnailPixels) return;
            thumbnailPixels = v;
            settings.ThumbnailPixels = v;
            if (ActivePreset is { } preset) settings.ThumbnailSize = preset;
            Raise(nameof(ThumbnailPixels));
            Raise(nameof(ThumbnailSize));
            Raise(nameof(ActivePreset));
            Raise(nameof(ThumbWidth));
            Raise(nameof(ThumbHeight));
            saveDue = true;
            saveTimer.Stop();
            saveTimer.Start();
        }
    }

    public ThumbnailSize ThumbnailSize => settings.ThumbnailSize;

    internal static int PixelsOf(ThumbnailSize size) => Presets.First(p => p.Size == size).Pixels;

    /// <summary>The settings window changed the thumbnail size: adopt it (the settings object is shared, so only the view needs to follow).</summary>
    public void AdoptThumbnailSizeFromSettings()
    {
        var v = Math.Clamp(settings.ThumbnailPixels, MinPixels, MaxPixels);
        if (v == thumbnailPixels) return;
        thumbnailPixels = v;
        Raise(nameof(ThumbnailPixels));
        Raise(nameof(ThumbnailSize));
        Raise(nameof(ActivePreset));
        Raise(nameof(ThumbWidth));
        Raise(nameof(ThumbHeight));
    }

    /// <summary>The settings window activated another workspace: follow it (the list may have a new entry).</summary>
    public void FollowActiveWorkspace(string name)
    {
        ReloadWorkspaceList();
        SelectedWorkspace = name;
    }

    /// <summary>The preset the slider currently sits on, null for in-between sizes.</summary>
    public ThumbnailSize? ActivePreset => Presets.Where(p => p.Pixels == thumbnailPixels).Select(p => (ThumbnailSize?)p.Size).FirstOrDefault();

    public double ThumbWidth => thumbnailPixels;
    public double ThumbHeight => Math.Round(thumbnailPixels * 0.7);

    public string CountText
    {
        get
        {
            var noun = all.Count == 1 ? "Aufnahme" : "Aufnahmen";
            return Items.Count == all.Count
                ? $"{all.Count} {noun} · {workspaceName}"
                : $"{Items.Count} von {all.Count} {noun} · {workspaceName}";
        }
    }

    public bool IsEmpty => Items.Count == 0;
    public string EmptyText => all.Count == 0 ? "Noch keine Aufnahmen in diesem Arbeitsbereich." : "Keine Treffer.";

    /// <summary>Transient note for the status bar (null = nothing to say).</summary>
    public string? Message
    {
        get => message;
        private set
        {
            message = value;
            Raise(nameof(Message));
        }
    }

    public bool ConfirmingDelete => deleteConfirmation.IsPending;

    public string DeleteQuestion => deleteConfirmation.Question;

    /// <summary>A new capture exists in the active workspace.</summary>
    public void NotifyCaptureAdded() => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        var version = ++refreshVersion;
        var current = store;
        var cleanup = orphanCleanupDue;
        orphanCleanupDue = false;
        IReadOnlyList<CaptureItem> list;
        try
        {
            list = await Task.Run(() =>
            {
                if (cleanup) RemoveOrphans(current);
                return current.List();
            });
        }
        catch (Exception ex)
        {
            ReportError("Aufnahmen konnten nicht gelesen werden", ex);
            return;
        }
        if (version != refreshVersion || current != store) return; // a newer reload or a workspace switch overtook this one

        all = list;
        var today = DateTimeOffset.Now;
        var labelled = DateGrouping.Flatten(all, today);
        var ids = new HashSet<string>(all.Select(i => i.Id), StringComparer.Ordinal);
        foreach (var stale in known.Keys.Where(id => !ids.Contains(id)).ToList()) known.Remove(stale);
        foreach (var (label, item) in labelled)
        {
            if (known.TryGetValue(item.Id, out var vm))
                vm.Update(item, label);
            else known[item.Id] = new CaptureViewModel(item, label, current, OnSelectionChanged);
        }
        ApplyFilter();
        ReloadWorkspaceList();
    }

    /// <summary>Re-reads the workspace directories (a workspace may have been created outside the window).</summary>
    public void ReloadWorkspaceList()
    {
        List<string> names;
        try
        {
            names = WorkspaceRegistry.List(layout).Where(n => !n.StartsWith('.')).ToList();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Arbeitsbereiche konnten nicht gelesen werden", ex);
            return;
        }
        if (names.SequenceEqual(Workspaces)) return;
        // one by one: emptying the list would make the selector drop its selection for good
        for (var i = Workspaces.Count - 1; i >= 0; i--)
            if (!names.Contains(Workspaces[i])) Workspaces.RemoveAt(i);
        for (var i = 0; i < names.Count; i++)
            if (i == Workspaces.Count || Workspaces[i] != names[i]) Workspaces.Insert(i, names[i]);
        Raise(nameof(ShowWorkspaceSelector));
        Raise(nameof(SelectedWorkspace));
    }

    /// <summary>Debug render only: start every thumbnail and wait until all are decoded.</summary>
    public Task LoadAllThumbnailsAsync() => Task.WhenAll(Items.Select(i => i.RequestThumbnailAsync()));

    /// <summary>Applies the typed search at once instead of after the pause.</summary>
    public void ApplyFilterNow()
    {
        searchTimer.Stop();
        ApplyFilter();
    }

    public void FlushSettings()
    {
        saveTimer.Stop();
        if (!saveDue) return;
        saveDue = false;
        try
        {
            shared.Save();
        }
        catch (Exception ex)
        {
            ReportError("Einstellungen konnten nicht gespeichert werden", ex);
        }
    }

    public void ShowMessage(string? text)
    {
        messageTimer.Stop();
        Message = text;
        if (text is not null) messageTimer.Start();
    }

    public List<CaptureViewModel> SelectedItems() => Items.Where(i => i.IsSelected).ToList();

    public void CancelDelete()
    {
        deleteConfirmation.Cancel();
        RaiseConfirm();
    }

    /// <summary>The only path that deletes files: runs after the user pressed "Löschen" in the status bar.</summary>
    public async Task ConfirmDeleteAsync()
    {
        var ids = deleteConfirmation.Confirm();
        RaiseConfirm();
        if (ids.Count == 0) return;
        if (RefuseWhileInEditor(ids)) return; // an editor may have opened since the question
        var store0 = store;
        var failed = await Task.Run(() =>
        {
            var failures = 0;
            foreach (var id in ids)
            {
                try
                {
                    store0.Delete(id);
                }
                catch (Exception ex)
                {
                    failures++;
                    AppLog.Error($"Aufnahme {id} konnte nicht in den Papierkorb verschoben werden", ex);
                }
            }
            return failures;
        });
        var deleted = ids.Count - failed;
        ShowMessage(failed == 0
            ? $"{deleted} {(deleted == 1 ? "Aufnahme" : "Aufnahmen")} in den Papierkorb verschoben."
            : $"{deleted} in den Papierkorb verschoben, {failed} nicht (siehe spruce.log).");
        await RefreshAsync(); // always, so the tiles show what is really left
    }

    /// <summary>Applies the typed name. False (with a message in the status bar) when it is not valid or already taken.</summary>
    public async Task<bool> CommitRenameAsync(CaptureViewModel item)
    {
        if (item.IsBusy) return false;
        var newId = item.EditText.Trim();
        if (newId == item.Id)
        {
            item.IsRenaming = false;
            return true;
        }
        if (RefuseWhileInEditor([item.Id])) return false;
        var error = CaptureNames.Validate(item.Id, newId, n => System.IO.File.Exists(layout.ImagePath(workspaceName, n)));
        if (error is not null)
        {
            ShowMessage(error);
            return false;
        }

        item.IsBusy = true;
        var store0 = store;
        var oldId = item.Id;
        try
        {
            await Task.Run(() => store0.Rename(oldId, newId));
        }
        catch (Exception ex)
        {
            AppLog.Error($"Umbenennen von {oldId} in \"{newId}\" fehlgeschlagen", ex);
            ShowMessage("Umbenennen fehlgeschlagen (siehe spruce.log).");
            return false;
        }
        finally
        {
            item.IsBusy = false;
        }
        item.IsRenaming = false;
        ShowMessage($"Umbenannt in \"{newId}\".");
        await RefreshAsync();
        foreach (var i in Items) i.IsSelected = string.Equals(i.Id, newId, StringComparison.Ordinal);
        return true;
    }

    public void CancelRename(CaptureViewModel item) => item.IsRenaming = false;

    /// <summary>
    /// Copies the selected captures (picture, original and annotations) next to themselves, e.g. for two variants of one
    /// screenshot; afterwards the copies are selected, so Bearbeiten or Strg+C act on them right away.
    /// </summary>
    public async Task DuplicateAsync()
    {
        var ids = SelectedItems().Select(i => i.Id).ToList();
        if (ids.Count == 0) return;
        var store0 = store;
        var (copies, failed) = await Task.Run(() =>
        {
            var made = new List<string>();
            var failures = 0;
            foreach (var id in ids)
            {
                try
                {
                    made.Add(store0.Duplicate(id));
                }
                catch (Exception ex)
                {
                    failures++;
                    AppLog.Error($"Aufnahme {id} konnte nicht dupliziert werden", ex);
                }
            }
            return (made, failures);
        });
        ShowMessage(failed > 0
            ? $"{copies.Count} dupliziert, {failed} nicht (siehe spruce.log)."
            : copies.Count == 1 ? $"Kopie erstellt: \"{copies[0]}\"." : $"{copies.Count} Kopien erstellt.");
        await RefreshAsync();
        if (copies.Count == 0) return;
        var wanted = new HashSet<string>(copies, StringComparer.Ordinal);
        foreach (var i in Items) i.IsSelected = wanted.Contains(i.Id);
    }

    public void BeginRename()
    {
        if (SelectedItems() is not [var item]) return;
        if (RefuseWhileInEditor([item.Id])) return;
        item.EditText = item.Id;
        item.IsRenaming = true;
        RenameStarted?.Invoke();
    }

    private bool HasSelection() => Items.Any(i => i.IsSelected);

    private void OnSelectionChanged()
    {
        RaiseCommandStates();
        if (ConfirmingDelete) CancelDelete(); // the question was about another selection
    }

    private void RaiseCommandStates()
    {
        foreach (var command in selectionCommands) command.RaiseCanExecuteChanged();
    }

    private void Edit()
    {
        if (SelectedItems().FirstOrDefault() is { } item) actions.Edit(workspaceName, item.Id);
    }

    public async Task CopyAsync()
    {
        var selected = SelectedItems();
        if (selected.Count == 0) return;
        var item = selected[0];
        try
        {
            var png = await Task.Run(() =>
            {
                var bytes = System.IO.File.ReadAllBytes(item.ImagePath);
                using var data = SKData.CreateCopy(bytes);
                using var codec = SKCodec.Create(data);
                return codec is null ? null : bytes;
            });
            if (png is null)
            {
                ShowMessage($"{item.Id} konnte nicht gelesen werden.");
                return;
            }
            if (!await clipboard.SetCaptureAsync(png, item.ImagePath))
                ShowMessage("Zwischenablage nicht verfügbar.");
            else
                ShowMessage(selected.Count == 1 ? "Aufnahme kopiert." : $"Erste von {selected.Count} markierten Aufnahmen kopiert.");
        }
        catch (Exception ex)
        {
            ReportError("Kopieren fehlgeschlagen", ex);
        }
    }

    private void AskDelete()
    {
        var ids = SelectedItems().Select(i => i.Id).ToList();
        if (RefuseWhileInEditor(ids)) return;
        deleteConfirmation.Ask(ids);
        RaiseConfirm();
    }

    /// <summary>
    /// A capture open in an editor is neither deleted nor renamed: the editor would save it back under the old name.
    /// True (with a status-bar message) when one of <paramref name="ids"/> is open.
    /// </summary>
    private bool RefuseWhileInEditor(IReadOnlyCollection<string> ids)
    {
        var open = ids.FirstOrDefault(id => actions.IsOpen(workspaceName, id));
        if (open is null) return false;
        ShowMessage($"„{open}“ ist im Editor geöffnet – bitte zuerst den Editor schließen.");
        return true;
    }

    private void RaiseConfirm()
    {
        Raise(nameof(ConfirmingDelete));
        Raise(nameof(DeleteQuestion));
    }

    private void Reveal()
    {
        try
        {
            actions.Reveal(SelectedItems().FirstOrDefault()?.ImagePath, layout.WorkspaceDir(workspaceName));
        }
        catch (Exception ex)
        {
            ReportError("Der Dateimanager konnte nicht geöffnet werden", ex);
        }
    }

    private void NewCapture(string? kind)
    {
        switch (kind)
        {
            case "Region": CaptureRequested?.Invoke(CaptureSource.Region, false); break;
            case "RegionEditor": CaptureRequested?.Invoke(CaptureSource.Region, true); break;
            case "FullScreen": CaptureRequested?.Invoke(CaptureSource.FullScreen, false); break;
        }
    }

    private void SwitchWorkspace(string name)
    {
        try
        {
            switchWorkspace(name);
            store = new WorkspaceStore(layout, name, remover);
            workspaceName = name;
        }
        catch (Exception ex)
        {
            ReportError("Arbeitsbereich konnte nicht gewechselt werden", ex);
            Raise(nameof(SelectedWorkspace));
            return;
        }
        known.Clear();
        all = [];
        orphanCleanupDue = true;
        CancelDelete();
        Items.Clear();
        Raise(nameof(WorkspaceName));
        Raise(nameof(SelectedWorkspace));
        ApplyFilter();
        _ = RefreshAsync();
    }

    /// <summary>
    /// Sends the left-overs of captures whose PNG was removed outside Spruce to the remover (Recycle Bin) and notes them in
    /// the log; never shows anything and never stops the list from loading. Runs on a background task.
    /// </summary>
    private static void RemoveOrphans(WorkspaceStore current)
    {
        try
        {
            var cleared = current.RemoveOrphans();
            if (cleared.Count > 0)
                AppLog.Write($"Verwaiste Begleitdateien entfernt (Papierkorb, Vorschau gelöscht): {string.Join(", ", cleared)}");
        }
        catch (Exception ex)
        {
            AppLog.Error("Verwaiste Begleitdateien konnten nicht entfernt werden", ex);
        }
    }

    /// <summary>Brings <see cref="Items"/> in line with the filter, touching as few entries as possible so scroll position and selection survive.</summary>
    private void ApplyFilter()
    {
        var query = searchText.Trim();
        var today = DateTimeOffset.Now;
        var wanted = new List<CaptureViewModel>();
        foreach (var (label, item) in DateGrouping.Flatten(all, today))
        {
            if (!known.TryGetValue(item.Id, out var vm)) continue;
            if (CaptureFilter.Matches(item.Id, label, query)) wanted.Add(vm);
        }

        var wantedSet = new HashSet<CaptureViewModel>(wanted);
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!wantedSet.Contains(Items[i])) Items.RemoveAt(i);
        }
        foreach (var vm in known.Values.Where(v => !wantedSet.Contains(v)))
        {
            vm.IsSelected = false;
            vm.IsRenaming = false;
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Items.Count && ReferenceEquals(Items[i], wanted[i])) continue;
            var at = Items.IndexOf(wanted[i]);
            if (at >= 0) Items.Move(at, i);
            else Items.Insert(i, wanted[i]);
        }

        var sizes = Items.GroupBy(i => i.GroupLabel).ToDictionary(g => g.Key, g => g.Count());
        for (var i = 0; i < Items.Count; i++)
        {
            Items[i].GroupCount = sizes[Items[i].GroupLabel];
            Items[i].IsFirstInGroup = i == 0 || Items[i - 1].GroupLabel != Items[i].GroupLabel;
        }

        RaiseCommandStates(); // a selected tile that left the list reports no selection change
        Raise(nameof(CountText));
        Raise(nameof(IsEmpty));
        Raise(nameof(EmptyText));
        Refreshed?.Invoke();
    }

    private void ReportError(string context, Exception ex)
    {
        AppLog.Error(context, ex);
        ShowMessage($"{context} (siehe spruce.log).");
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
