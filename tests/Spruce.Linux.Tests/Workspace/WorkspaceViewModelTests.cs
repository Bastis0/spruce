using SkiaSharp;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Workspace;

namespace Spruce.Linux.Tests.Workspace;

public sealed class WorkspaceViewModelTests : IDisposable
{
    private const string Standard = WorkspaceRegistry.DefaultWorkspace;
    private readonly string root = TempDirectory.NewPath("spruce-workspace");
    private readonly PathLayout layout;
    private readonly FakeRemover remover = new();
    private readonly FakeClipboard clipboard = new();
    private readonly List<(string Workspace, string Id)> edited = [];
    private readonly List<(string? File, string Folder)> revealed = [];
    private readonly SharedSettings settings;
    private Func<string, string, bool> isOpen = (_, _) => false;

    public WorkspaceViewModelTests()
    {
        layout = new PathLayout(root);
        settings = new SharedSettings(new SettingsStore(layout));
        var store = new WorkspaceStore(layout, Standard);
        using var bmp = new SKBitmap(10, 10);
        store.Add(bmp, DateTimeOffset.Now.AddMinutes(-2));
        store.Add(bmp, DateTimeOffset.Now.AddDays(-40));
    }

    public void Dispose() => TempDirectory.Delete(root);

    private sealed class FakeRemover : IFileRemover
    {
        public List<string> Removed { get; } = [];

        public void Remove(string path)
        {
            Removed.Add(path);
            File.Delete(path);
        }
    }

    private sealed class FakeClipboard : IClipboardTarget
    {
        public List<string?> Files { get; } = [];
        public bool Works { get; set; } = true;

        public Task<bool> SetCaptureAsync(byte[] png, string? filePath)
        {
            Files.Add(filePath);
            return Task.FromResult(Works);
        }
    }

    private async Task<WorkspaceViewModel> Open()
    {
        var vm = new WorkspaceViewModel(layout, settings, Standard, _ => { }, remover, clipboard,
            new WorkspaceActions((w, id) => edited.Add((w, id)), (w, id) => isOpen(w, id), (file, folder) => revealed.Add((file, folder))));
        await vm.RefreshAsync();
        return vm;
    }

    private static bool[] Enabled(WorkspaceViewModel vm) =>
        [vm.EditCommand.CanExecute(null), vm.CopyCommand.CanExecute(null), vm.DeleteCommand.CanExecute(null), vm.DuplicateCommand.CanExecute(null)];

    [Fact]
    public void Liste_NeuesteZuerst_UndJedeGruppeBeginntEinmal() => OneThread.Run(async () =>
    {
        var vm = await Open();

        Assert.Equal(2, vm.Items.Count);
        Assert.True(vm.Items[0].TakenAt > vm.Items[1].TakenAt);
        Assert.Equal([true, true], vm.Items.Select(i => i.IsFirstInGroup));
        await vm.DuplicateAsync(); // nothing selected
        vm.Items[0].IsSelected = true;
        await vm.DuplicateAsync();
        Assert.Equal([true, false, true], vm.Items.Select(i => i.IsFirstInGroup));
        Assert.Equal($"3 Aufnahmen · {Standard}", vm.CountText);
    });

    [Fact]
    public void Suche_FiltertUndHebtDieAuswahlVerborgenerAuf() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var old = vm.Items[1];
        old.IsSelected = true;

        vm.SearchText = vm.Items[0].Id;
        vm.ApplyFilterNow();

        Assert.Single(vm.Items);
        Assert.False(old.IsSelected);
        Assert.Equal($"1 von 2 Aufnahmen · {Standard}", vm.CountText);
        Assert.Equal([false, false, false, false], Enabled(vm));
    });

    [Fact]
    public void Befehle_SindNurMitAuswahlAktiv_AuchNachDemLoeschen() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var changes = 0;
        vm.DeleteCommand.CanExecuteChanged += (_, _) => changes++;
        Assert.Equal([false, false, false, false], Enabled(vm));

        vm.Items[0].IsSelected = true;
        Assert.Equal([true, true, true, true], Enabled(vm));
        Assert.True(changes > 0);

        vm.DeleteCommand.Execute(null);
        Assert.Equal("1 Aufnahme in den Papierkorb verschieben?", vm.DeleteQuestion);
        changes = 0;
        await vm.ConfirmDeleteAsync();

        Assert.Equal([false, false, false, false], Enabled(vm));
        Assert.True(changes > 0);
        Assert.Single(vm.Items);
        Assert.Single(remover.Removed);
        Assert.Equal("1 Aufnahme in den Papierkorb verschoben.", vm.Message);
    });

    [Fact]
    public void Duplizieren_LegtKopieNebenDasOriginal_UndWaehltSieAus() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var item = vm.Items[0];
        item.IsSelected = true;

        await vm.DuplicateAsync();

        var copy = Assert.Single(vm.Items, i => i.IsSelected);
        Assert.Equal(item.Id + "_2", copy.Id);
        Assert.Equal($"Kopie erstellt: \"{copy.Id}\".", vm.Message);
        Assert.True(File.Exists(layout.ImagePath(Standard, item.Id)));
    });

    [Fact]
    public void Umbenennen_BenenntUm_UndWaehltDieNeueAus() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var item = vm.Items[0];
        item.IsSelected = true;
        vm.RenameCommand.Execute(null);
        Assert.True(item.IsRenaming);
        item.EditText = "Anleitung";

        Assert.True(await vm.CommitRenameAsync(item));

        Assert.True(File.Exists(layout.ImagePath(Standard, "Anleitung")));
        Assert.Equal("Anleitung", Assert.Single(vm.Items, i => i.IsSelected).Id);
    });

    [Fact]
    public void ImEditorGeoeffnet_WirdWederGeloeschtNochUmbenannt_AuchNachDerFrage() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var item = vm.Items[0];
        item.IsSelected = true;
        vm.DeleteCommand.Execute(null); // asked before the editor opened
        isOpen = (w, id) => w == Standard && id == item.Id;

        await vm.ConfirmDeleteAsync();
        Assert.Contains("ist im Editor geöffnet", vm.Message);
        vm.DeleteCommand.Execute(null);
        Assert.False(vm.ConfirmingDelete);
        vm.BeginRename();
        Assert.False(item.IsRenaming);
        item.EditText = "Neu";
        Assert.False(await vm.CommitRenameAsync(item));

        Assert.Empty(remover.Removed);
        Assert.True(File.Exists(layout.ImagePath(Standard, item.Id)));
    });

    /// <summary>Under Linux "a" and "A" are two captures; mixing them up would delete the wrong one.</summary>
    [Fact]
    public void GrossUndKleinschreibung_SindZweiAufnahmen() => OneThread.Run(async () =>
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()) return;
        using var bmp = new SKBitmap(10, 10);
        var store = new WorkspaceStore(layout, Standard);
        var one = store.Add(bmp, DateTimeOffset.Now);
        var two = store.Add(bmp, DateTimeOffset.Now.AddHours(-1));
        File.Move(layout.ImagePath(Standard, one), layout.ImagePath(Standard, "a"));
        File.Move(layout.ImagePath(Standard, two), layout.ImagePath(Standard, "A"));

        var vm = await Open();
        Assert.Equal(4, vm.Items.Count);
        var lower = Assert.Single(vm.Items, i => i.Id == "a");
        Assert.Single(vm.Items, i => i.Id == "A");

        lower.IsSelected = true;
        vm.DeleteCommand.Execute(null);
        await vm.ConfirmDeleteAsync();

        Assert.False(File.Exists(layout.ImagePath(Standard, "a")));
        Assert.True(File.Exists(layout.ImagePath(Standard, "A")));

        foreach (var i in vm.Items.Where(i => i.Id == "A")) i.IsSelected = true;
        File.Copy(layout.ImagePath(Standard, "A"), layout.ImagePath(Standard, "a"));
        await vm.RefreshAsync();
        foreach (var i in vm.Items) i.IsSelected = i.Id is "a" or "A";
        vm.DeleteCommand.Execute(null);
        Assert.Equal("2 Aufnahmen in den Papierkorb verschieben?", vm.DeleteQuestion);
    });

    [Fact]
    public void Kopieren_GibtDieDateiAnDieZwischenablage() => OneThread.Run(async () =>
    {
        var vm = await Open();
        vm.Items[0].IsSelected = true;

        await vm.CopyAsync();
        Assert.Equal([layout.ImagePath(Standard, vm.Items[0].Id)], clipboard.Files);
        Assert.Equal("Aufnahme kopiert.", vm.Message);

        clipboard.Works = false;
        await vm.CopyAsync();
        Assert.Equal("Zwischenablage nicht verfügbar.", vm.Message);

        File.WriteAllText(vm.Items[0].ImagePath, "kein Bild");
        await vm.CopyAsync();
        Assert.Equal($"{vm.Items[0].Id} konnte nicht gelesen werden.", vm.Message);
        Assert.Equal(2, clipboard.Files.Count);
    });

    [Fact]
    public void Bearbeiten_Zeigen_UndNeueAufnahme_RufenDieRichtigenStellen() => OneThread.Run(async () =>
    {
        var vm = await Open();
        var captures = new List<(CaptureSource, bool)>();
        vm.CaptureRequested += (source, editor) => captures.Add((source, editor));

        vm.RevealCommand.Execute(null);
        vm.Items[0].IsSelected = true;
        vm.RevealCommand.Execute(null);
        vm.EditCommand.Execute(null);
        foreach (var kind in new[] { "Region", "RegionEditor", "FullScreen", "ActiveWindow" }) vm.NewCaptureCommand.Execute(kind);

        var folder = layout.WorkspaceDir(Standard);
        Assert.Equal([(null, folder), (vm.Items[0].ImagePath, folder)], revealed);
        Assert.Equal([(Standard, vm.Items[0].Id)], edited);
        Assert.Equal([(CaptureSource.Region, false), (CaptureSource.Region, true), (CaptureSource.FullScreen, false)], captures);
    });

    [Fact]
    public void Arbeitsbereich_WechselnLeertAuswahlUndFrage() => OneThread.Run(async () =>
    {
        WorkspaceRegistry.Create(layout, "Zweiter");
        var vm = await Open();
        Assert.True(vm.ShowWorkspaceSelector);
        vm.Items[0].IsSelected = true;
        vm.DeleteCommand.Execute(null);

        vm.SelectedWorkspace = "Zweiter";
        await vm.RefreshAsync();

        Assert.False(vm.ConfirmingDelete);
        Assert.True(vm.IsEmpty);
        Assert.Equal("Noch keine Aufnahmen in diesem Arbeitsbereich.", vm.EmptyText);
        Assert.Equal([false, false, false, false], Enabled(vm));
        vm.SelectedWorkspace = null!; // the list control does this while it is refilled
        Assert.Equal("Zweiter", vm.WorkspaceName);
    });

    [Fact]
    public void Vorschaugroesse_WirdBegrenzt_GemerktUndGespeichert() => OneThread.Run(async () =>
    {
        var vm = await Open();

        vm.SetPresetCommand.Execute(ThumbnailSize.Large);
        Assert.Equal(260, vm.ThumbnailPixels);
        Assert.Equal(182, vm.ThumbHeight);
        Assert.Equal(ThumbnailSize.Large, vm.ActivePreset);
        vm.ThumbnailPixels = 5000;
        Assert.Equal(400, vm.ThumbnailPixels);
        vm.FlushSettings();

        Assert.Equal(400, new SettingsStore(layout).Load().ThumbnailPixels);
    });

    /// <summary>A combo box loses its selection when its list is emptied, so names are only added and removed singly.</summary>
    [Fact]
    public async Task NeueArbeitsbereiche_LassenDieVorhandenenInDerListeStehen()
    {
        var vm = await Open();
        var emptied = false;
        vm.Workspaces.CollectionChanged += (_, e) =>
            emptied |= e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset
                || e.OldItems?.Contains(Standard) == true;

        WorkspaceRegistry.Create(layout, "Zulu");
        WorkspaceRegistry.Create(layout, "Alpha");
        vm.ReloadWorkspaceList();

        Assert.False(emptied);
        Assert.Equal(["Alpha", Standard, "Zulu"], vm.Workspaces);

        Directory.Delete(layout.WorkspaceDir("Alpha"), true);
        vm.ReloadWorkspaceList();
        Assert.False(emptied);
        Assert.Equal([Standard, "Zulu"], vm.Workspaces);
    }
}
