using Avalonia.Input;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Platform;
using Spruce.Linux.Settings;

namespace Spruce.Linux.Tests.Settings;

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-settings");
    private readonly PathLayout layout;
    private readonly SharedSettings shared;
    private readonly FakeKeys keys = new();
    private readonly FakeRunKey runKey = new();
    private readonly List<string> activated = [];
    private readonly List<string> opened = [];

    public SettingsViewModelTests()
    {
        layout = new PathLayout(root);
        layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
        shared = new SharedSettings(new SettingsStore(layout));
    }

    public void Dispose() => TempDirectory.Delete(root);

    private AppSettings Stored => new SettingsStore(layout).Load();

    private SettingsViewModel Create(string? program = "/opt/Spruce.AppImage") => new(new SettingsEnvironment(
        layout, shared, keys, new AutostartService(runKey), program,
        name => { activated.Add(name); shared.Current.ActiveWorkspace = name; }, opened.Add, "1.2.3", action => action()));

    private sealed class FakeKeys : IGlobalKeys
    {
        public bool CanSetUp { get; set; } = true;
        public bool Installed { get; set; }
        public Dictionary<HotkeyAction, string> Keys { get; } = [];
        public int SetUps { get; private set; }

        public string? TriggerOf(HotkeyAction action) => Keys.TryGetValue(action, out var key) ? key : null;

        public bool CanEdit { get; set; }
        public List<(HotkeyAction, int)> Assigned { get; } = [];
        public string? Refusal { get; set; }
        public Action<int>? Receiver { get; private set; }
        public void Record(Action<int>? receiver) => Receiver = receiver;

        public Task<string?> AssignAsync(HotkeyAction action, int key)
        {
            Assigned.Add((action, key));
            return Task.FromResult(Refusal);
        }

        public Task SetUpAsync()
        {
            SetUps++;
            Installed = true;
            Keys[HotkeyAction.CaptureQuick] = "Print";
            Keys[HotkeyAction.ColorPicker] = "";
            return Task.CompletedTask;
        }

        public Action? InSystemSettings { get; set; }

        public Task RefreshAsync()
        {
            InSystemSettings?.Invoke();
            return Task.CompletedTask;
        }

        public Task RemoveAsync()
        {
            Installed = false;
            Keys.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRunKey : IRunKey
    {
        public string? Value { get; set; }
        public bool Fail { get; set; }

        public string? Read(string name) => Value;

        public void Write(string name, string value)
        {
            if (Fail) throw new UnauthorizedAccessException();
            Value = value;
        }

        public void Delete(string name) => Value = null;
    }

    [Fact]
    public async Task Tasten_ZeigenWasDasSystemVergibt_OhneAktivesFenster()
    {
        var vm = Create();
        Assert.Equal(7, vm.HotkeyRows.Count);
        Assert.DoesNotContain(vm.HotkeyRows, r => r.Action == HotkeyAction.CaptureActiveWindow);
        Assert.All(vm.HotkeyRows, r => Assert.Equal("nicht eingerichtet", r.Key));
        Assert.True(vm.SetUpCommand.CanExecute(null));
        Assert.False(vm.RemoveCommand.CanExecute(null));

        await vm.SetUpKeysAsync();

        Assert.Equal("Print", vm.HotkeyRows.Single(r => r.Action == HotkeyAction.CaptureQuick).Key);
        Assert.Equal("keine Taste vergeben", vm.HotkeyRows.Single(r => r.Action == HotkeyAction.ColorPicker).Key);
        Assert.Equal("nicht eingerichtet", vm.HotkeyRows.Single(r => r.Action == HotkeyAction.OpenWorkspace).Key);
        Assert.True(vm.RemoveCommand.CanExecute(null));

        await vm.RemoveKeysAsync();
        Assert.All(vm.HotkeyRows, r => Assert.Equal("nicht eingerichtet", r.Key));
    }

    [Fact]
    public async Task Tasten_InDenSystemeinstellungenGeaendert_DieListeFolgt()
    {
        var vm = Create();
        await vm.SetUpKeysAsync();
        keys.InSystemSettings = () => keys.Keys[HotkeyAction.ColorPicker] = "Meta+C";

        await vm.RefreshKeysAsync();

        Assert.Equal("Meta+C", vm.HotkeyRows.Single(r => r.Action == HotkeyAction.ColorPicker).Key);
    }

    private static HotkeyRowViewModel Row(SettingsViewModel vm, HotkeyAction action) => vm.HotkeyRows.Single(r => r.Action == action);

    private SettingsViewModel Recording(HotkeyAction action)
    {
        keys.CanEdit = true;
        var vm = Create();
        Row(vm, action).RecordCommand.Execute(null);
        return vm;
    }

    [Fact]
    public async Task Feld_NimmtDieGedrueckteKombinationAuf()
    {
        var vm = Recording(HotkeyAction.CaptureFullScreen);
        Assert.True(vm.IsRecording);
        Assert.Equal("Taste drücken …", Row(vm, HotkeyAction.CaptureFullScreen).Shown);

        await vm.KeyPressedAsync(Key.LeftCtrl, KeyModifiers.Control); // still waiting for the key itself
        Assert.True(vm.IsRecording);
        await vm.KeyPressedAsync(Key.F9, KeyModifiers.Control);

        Assert.False(vm.IsRecording);
        Assert.Equal([(HotkeyAction.CaptureFullScreen, QtKeys.From(Key.F9, KeyModifiers.Control)!.Value)], keys.Assigned);
        Assert.Null(vm.KeyMessage);
        Assert.Null(keys.Receiver);
    }

    [Fact]
    public async Task Feld_EscBrichtAb_EntfEntfernt_UnbrauchbaresWartetWeiter()
    {
        var vm = Recording(HotkeyAction.CaptureQuick);
        await vm.KeyPressedAsync(Key.S, KeyModifiers.None);
        Assert.True(vm.IsRecording);
        Assert.NotNull(vm.KeyMessage);
        await vm.KeyPressedAsync(Key.Escape, KeyModifiers.None);
        Assert.False(vm.IsRecording);
        Assert.Null(vm.KeyMessage);
        Assert.Empty(keys.Assigned);

        Row(vm, HotkeyAction.CaptureQuick).RecordCommand.Execute(null);
        await vm.KeyPressedAsync(Key.Delete, KeyModifiers.None);
        Assert.Equal([(HotkeyAction.CaptureQuick, 0)], keys.Assigned);
    }

    [Fact]
    public async Task Feld_EineSchonVonSpruceBelegteTasteKommtVomSystem_UndDieAblehnungWirdGezeigt()
    {
        keys.Refusal = "Druck gehört schon zu „Spruce: Bereich aufnehmen“.";
        var vm = Recording(HotkeyAction.CaptureEdit);

        keys.Receiver!(0x01000009); // the desktop swallowed the key press and ran the shortcut instead
        await Task.Yield();

        Assert.Equal([(HotkeyAction.CaptureEdit, 0x01000009)], keys.Assigned);
        Assert.Equal(keys.Refusal, vm.KeyMessage);
        Assert.False(vm.IsRecording);
    }

    [Fact]
    public void Feld_NurWoDasSystemEsErlaubt()
    {
        var vm = Create();
        Assert.False(vm.CanEditKeys);
        Row(vm, HotkeyAction.CaptureQuick).RecordCommand.Execute(null);
        Assert.False(vm.IsRecording);
    }

    [Fact]
    public void Tasten_OhneAppImage_LassenSichNichtEinrichten()
    {
        keys.CanSetUp = false;
        Assert.False(Create().SetUpCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Neu", null)]
    [InlineData("standard", "Diesen Arbeitsbereich gibt es schon.")]
    public void NeuerArbeitsbereich_Pruefung(string name, string? problem)
    {
        var vm = Create();
        vm.NewWorkspaceName = name;
        Assert.Equal(problem, vm.NewWorkspaceProblem);
        Assert.Equal(name.Length > 0 && problem is null, vm.CreateWorkspaceCommand.CanExecute(null));
    }

    [Fact]
    public void Arbeitsbereich_AnlegenUndErstDannAktivieren()
    {
        var vm = Create();
        vm.NewWorkspaceName = " Kunde ";
        vm.CreateWorkspaceCommand.Execute(null);

        Assert.True(Directory.Exists(layout.WorkspaceDir("Kunde")));
        Assert.Equal("", vm.NewWorkspaceName);
        Assert.Empty(activated);
        Assert.Equal("„Kunde“ ist angelegt. Mit „Aktivieren“ wird er benutzt.", vm.WorkspaceMessage);

        var row = vm.Workspaces.Single(w => w.Name == "Kunde");
        Assert.True(row.CanActivate);
        row.RevealCommand.Execute(null);
        row.ActivateCommand.Execute(null);

        Assert.Equal([layout.WorkspaceDir("Kunde")], opened);
        Assert.Equal(["Kunde"], activated);
        Assert.True(vm.Workspaces.Single(w => w.Name == "Kunde").IsActive);
        Assert.False(vm.Workspaces.Single(w => w.Name == "Standard").IsActive);
    }

    [Fact]
    public void Farbe_WirdGeprueftNormalisiertGemerktUndGemeldet()
    {
        var vm = Create();
        var told = 0;
        void Count() => told++;
        SettingsEvents.AnnotationDefaultsChanged += Count;
        try
        {
            vm.DefaultColor = "1f5c3b";
            Assert.Equal("#1F5C3B", vm.DefaultColor);
            vm.DefaultColor = "grün";
            Assert.Equal("#1F5C3B", vm.DefaultColor);
            Assert.Equal("Farbe bitte als #RRGGBB angeben.", vm.ColorMessage);
            vm.DefaultStrokeWidth = 99;
            vm.FlushSettings();
        }
        finally { SettingsEvents.AnnotationDefaultsChanged -= Count; }

        Assert.Equal(2, told);
        Assert.Equal(40, Stored.DefaultStrokeWidth);
        Assert.Equal("40 px", vm.DefaultStrokeWidthText);
        Assert.Equal("#1F5C3B", Stored.DefaultAnnotationColor);
    }

    [Fact]
    public void Verzoegerung_UndVorschaugroesse()
    {
        var vm = Create();
        vm.CaptureDelaySeconds = 99;
        vm.SetThumbnailCommand.Execute(ThumbnailSize.Large);
        vm.FlushSettings();

        Assert.Equal("30 s", vm.CaptureDelayText);
        Assert.Equal(30, Stored.CaptureDelaySeconds);
        Assert.Equal(260, Stored.ThumbnailPixels);
        Assert.Equal(ThumbnailSize.Large, Assert.Single(vm.ThumbnailChoices, c => c.IsActive).Size);
    }

    [Fact]
    public void Autostart_AnUndAus_ZeigtDenWirklichenStand()
    {
        var vm = Create();
        Assert.False(vm.Autostart);
        vm.Autostart = true;
        Assert.Equal("\"/opt/Spruce.AppImage\"", runKey.Value);
        Assert.True(Create().Autostart);
        vm.Autostart = false;
        Assert.Null(runKey.Value);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("/opt/Spruce.AppImage", true)]
    public void Autostart_Unmoeglich_SetztDenHakenZurueckMitHinweis(string? program, bool fail)
    {
        runKey.Fail = fail;
        var vm = Create(program);
        var raised = 0;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.Autostart)) raised++; };

        vm.Autostart = true;

        Assert.False(vm.Autostart);
        Assert.Equal(1, raised);
        Assert.Equal("Autostart konnte nicht geändert werden – Details in spruce.log", vm.AutostartMessage);
    }

    [Fact]
    public void System_ZeigtDatenordnerUndVersion()
    {
        var vm = Create();
        vm.OpenDataFolderCommand.Execute(null);
        Assert.Equal(layout.DataRoot, vm.DataFolder);
        Assert.Equal([layout.DataRoot], opened);
        Assert.Equal("Version 1.2.3", vm.VersionText);
    }
}
