using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.App.Capture;
using Spruce.App.Clipboard;
using Spruce.App.Editor;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Workspace;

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
    private readonly AppSettings settings;
    private readonly Action saveSettings;
    private readonly Action<string>? switchWorkspace;
    private readonly IFileRemover? remover;
    private readonly Dictionary<string, CaptureViewModel> known = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer saveTimer;
    private readonly DispatcherTimer searchTimer;
    private readonly DispatcherTimer messageTimer;
    private WorkspaceStore store;
    private string workspaceName;
    private IReadOnlyList<CaptureItem> all = [];
    private readonly DeleteConfirmation deleteConfirmation = new();
    private int refreshVersion;
    private bool orphanCleanupDue = true; // once when the window opens and after each workspace switch, not on every refresh
    private bool saveDue;
    private int thumbnailPixels;
    private string searchText = "";
    private string? message;

    /// <param name="remover">What deleting does with the files; the app passes the Recycle Bin, null deletes permanently.</param>
    public WorkspaceViewModel(PathLayout layout, AppSettings settings, Action saveSettings, string workspace, Action<string>? switchWorkspace = null,
        IFileRemover? remover = null)
    {
        this.layout = layout;
        this.settings = settings;
        this.saveSettings = saveSettings;
        this.switchWorkspace = switchWorkspace;
        this.remover = remover;
        workspaceName = workspace;
        store = new WorkspaceStore(layout, workspace, remover);
        thumbnailPixels = Math.Clamp(settings.ThumbnailPixels, MinPixels, MaxPixels);

        ItemsView = new ListCollectionView(Items);
        ItemsView.GroupDescriptions!.Add(new PropertyGroupDescription(nameof(CaptureViewModel.GroupLabel)));

        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        saveTimer.Tick += (_, _) => FlushSettings();
        searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        searchTimer.Tick += (_, _) =>
        {
            searchTimer.Stop();
            ApplyFilter();
        };
        messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        messageTimer.Tick += (_, _) => ShowMessage(null);

        EditCommand = new RelayCommand(_ => Edit(), HasSelection);
        CopyCommand = new RelayCommand(_ => _ = CopyAsync(), HasSelection);
        RenameCommand = new RelayCommand(_ => BeginRename(), () => SelectedItems().Count == 1);
        DuplicateCommand = new RelayCommand(_ => _ = DuplicateAsync(), HasSelection);
        DeleteCommand = new RelayCommand(_ => AskDelete(), HasSelection);
        RevealInExplorerCommand = new RelayCommand(_ => RevealInExplorer());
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

    public ObservableCollection<CaptureViewModel> Items { get; } = [];
    public ListCollectionView ItemsView { get; }
    public ObservableCollection<string> Workspaces { get; } = [];

    public ICommand EditCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand RevealInExplorerCommand { get; }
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
        var ids = new HashSet<string>(all.Select(i => i.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var stale in known.Keys.Where(id => !ids.Contains(id)).ToList()) known.Remove(stale);
        foreach (var (label, item) in labelled)
        {
            if (known.TryGetValue(item.Id, out var vm))
            {
                var oldLabel = vm.GroupLabel;
                vm.Update(item, label);
                if (oldLabel != label) Items.Remove(vm); // midnight passed: re-inserted below so the grouping view regroups it
            }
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
        Workspaces.Clear();
        foreach (var n in names) Workspaces.Add(n);
        Raise(nameof(ShowWorkspaceSelector));
        Raise(nameof(SelectedWorkspace));
    }

    /// <summary>Debug render only: start every thumbnail and wait until all are decoded.</summary>
    public Task LoadAllThumbnailsAsync() => Task.WhenAll(Items.Select(i => i.RequestThumbnailAsync()));

    public void FlushSettings()
    {
        saveTimer.Stop();
        if (!saveDue) return;
        saveDue = false;
        try
        {
            saveSettings();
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
        foreach (var i in Items) i.IsSelected = string.Equals(i.Id, newId, StringComparison.OrdinalIgnoreCase);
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
        var wanted = new HashSet<string>(copies, StringComparer.OrdinalIgnoreCase);
        foreach (var i in Items) i.IsSelected = wanted.Contains(i.Id);
    }

    public void BeginRename()
    {
        if (SelectedItems() is not [var item]) return;
        if (RefuseWhileInEditor([item.Id])) return;
        item.EditText = item.Id;
        item.IsRenaming = true;
    }

    private bool HasSelection() => Items.Any(i => i.IsSelected);

    private void OnSelectionChanged()
    {
        CommandManager.InvalidateRequerySuggested();
        if (ConfirmingDelete) CancelDelete(); // the question was about another selection
    }

    private void Edit()
    {
        if (SelectedItems().FirstOrDefault() is { } item) EditorLauncher.Open?.Invoke(workspaceName, item.Id, null);
    }

    private async Task CopyAsync()
    {
        var selected = SelectedItems();
        if (selected.Count == 0) return;
        var item = selected[0];
        try
        {
            using var bitmap = await Task.Run(() =>
            {
                using var stream = ThumbnailLoader.OpenShared(item.ImagePath);
                return SKBitmap.Decode(stream);
            });
            if (bitmap is null)
            {
                ShowMessage($"{item.Id} konnte nicht gelesen werden.");
                return;
            }
            if (!ClipboardService.SetCapture(bitmap, item.ImagePath))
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
        var isOpen = EditorLauncher.IsOpen;
        var open = isOpen is null ? null : ids.FirstOrDefault(id => isOpen(workspaceName, id));
        if (open is null) return false;
        ShowMessage($"„{open}“ ist im Editor geöffnet – bitte zuerst den Editor schließen.");
        return true;
    }

    private void RaiseConfirm()
    {
        Raise(nameof(ConfirmingDelete));
        Raise(nameof(DeleteQuestion));
    }

    private void RevealInExplorer()
    {
        try
        {
            var item = SelectedItems().FirstOrDefault();
            var arguments = item is null ? $"\"{layout.WorkspaceDir(workspaceName)}\"" : $"/select,\"{item.ImagePath}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ReportError("Explorer konnte nicht geöffnet werden", ex);
        }
    }

    private void NewCapture(string? kind)
    {
        switch (kind)
        {
            case "Region": CaptureRequested?.Invoke(CaptureSource.Region, false); break;
            case "RegionEditor": CaptureRequested?.Invoke(CaptureSource.Region, true); break;
            case "ActiveWindow": CaptureRequested?.Invoke(CaptureSource.ActiveWindow, false); break;
            case "FullScreen": CaptureRequested?.Invoke(CaptureSource.FullScreen, false); break;
        }
    }

    private void SwitchWorkspace(string name)
    {
        try
        {
            switchWorkspace?.Invoke(name);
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
