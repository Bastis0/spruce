using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Spruce.App.Hotkeys;
using Spruce.App.Settings;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Tests;

public sealed class HotkeyKeyMapTests
{
    [Theory]
    [InlineData(Key.Snapshot, ModifierKeys.None, 0x2Cu, HotkeyModifiers.None)]
    [InlineData(Key.Snapshot, ModifierKeys.Alt, 0x2Cu, HotkeyModifiers.Alt)]
    [InlineData(Key.S, ModifierKeys.Control | ModifierKeys.Shift, (uint)'S', HotkeyModifiers.Ctrl | HotkeyModifiers.Shift)]
    [InlineData(Key.D5, ModifierKeys.Windows, (uint)'5', HotkeyModifiers.Win)]
    [InlineData(Key.F12, ModifierKeys.None, 0x7Bu, HotkeyModifiers.None)]
    [InlineData(Key.Space, ModifierKeys.Control, 0x20u, HotkeyModifiers.Ctrl)]
    [InlineData(Key.Return, ModifierKeys.None, 0x0Du, HotkeyModifiers.None)]
    [InlineData(Key.PageDown, ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows, 0x22u,
        HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win)]
    public void Translate_LiefertDenHotkey(Key key, ModifierKeys modifiers, uint virtualKey, HotkeyModifiers expected)
    {
        var result = HotkeyKeyMap.Translate(key, modifiers);

        Assert.Equal(RecordedKeyKind.Hotkey, result.Kind);
        Assert.Equal(new Hotkey(expected, virtualKey), result.Hotkey);
    }

    [Theory]
    [InlineData(Key.LeftCtrl)]
    [InlineData(Key.RightCtrl)]
    [InlineData(Key.LeftAlt)]
    [InlineData(Key.RightAlt)]
    [InlineData(Key.LeftShift)]
    [InlineData(Key.RightShift)]
    [InlineData(Key.LWin)]
    [InlineData(Key.RWin)]
    public void Translate_EinzelnerModifikatorIstKeinHotkey(Key key)
    {
        Assert.Equal(RecordedKeyKind.Modifier, HotkeyKeyMap.Translate(key, ModifierKeys.Control).Kind);
    }

    [Theory]
    [InlineData(Key.NumPad0)]
    [InlineData(Key.OemPlus)]
    [InlineData(Key.CapsLock)]
    [InlineData(Key.None)]
    public void Translate_TastenOhneNamenWerdenAbgelehnt(Key key)
    {
        Assert.Equal(RecordedKeyKind.Unsupported, HotkeyKeyMap.Translate(key, ModifierKeys.None).Kind);
    }

    [Fact]
    public void Translate_ErgebnisUeberlebtSpeichernUndLaden()
    {
        var hotkey = HotkeyKeyMap.Translate(Key.Snapshot, ModifierKeys.Control | ModifierKeys.Alt).Hotkey;
        Assert.Equal(hotkey, Hotkey.Parse(hotkey.ToStorageString()));
    }
}

public sealed class PrintScreenPolicyTests
{
    private sealed class FakeKey(int? value) : IPrintScreenKey
    {
        public int? Value { get; private set; } = value;

        public int? Read() => Value;

        public void Write(int newValue) => Value = newValue;
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void IsPrintScreenTakenByWindows_LiestDenWert(int stored, bool taken)
    {
        Assert.Equal(taken, PrintScreenPolicy.IsPrintScreenTakenByWindows(new FakeKey(stored)));
    }

    [Fact]
    public void FehlenderWert_IstAufWindows11BelegtAufAelterenFrei()
    {
        Assert.True(PrintScreenPolicy.IsPrintScreenTakenByWindows(new FakeKey(null), isWindows11: true));
        Assert.False(PrintScreenPolicy.IsPrintScreenTakenByWindows(new FakeKey(null), isWindows11: false));
    }

    [Fact]
    public void ClaimPrintScreen_SchreibtNullUndEins()
    {
        var key = new FakeKey(1);

        PrintScreenPolicy.ClaimPrintScreen(key, true);
        Assert.Equal(0, key.Value);
        Assert.False(PrintScreenPolicy.IsPrintScreenTakenByWindows(key));

        PrintScreenPolicy.ClaimPrintScreen(key, false);
        Assert.Equal(1, key.Value);
        Assert.True(PrintScreenPolicy.IsPrintScreenTakenByWindows(key));
    }
}

/// <summary>The settings window's logic against fakes: nothing here touches the registry or registers a real hotkey.</summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-settings");
    private readonly PathLayout layout;
    private readonly AppSettings settings = new();
    private readonly FakeHotkeys hotkeys = new();
    private readonly FakeRunKey runKey = new();
    private readonly FakePrintScreen printScreen = new();
    private readonly List<string> activated = [];
    private readonly List<string> revealed = [];
    private int saves;

    public SettingsViewModelTests()
    {
        layout = new PathLayout(root);
        layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
    }

    public void Dispose()
    {
        TempDirectory.Delete(root);
    }

    private SettingsViewModel Create(string? exePath = @"C:\Tools\Spruce.exe") => new(new SettingsEnvironment(
        layout, settings, () => saves++, hotkeys, new AutostartService(runKey), exePath, printScreen,
        name => { activated.Add(name); settings.ActiveWorkspace = name; }, revealed.Add, "1.2.3"));

    private sealed class FakeHotkeys : IHotkeyHost
    {
        public Dictionary<HotkeyAction, Hotkey> EffectiveMap { get; } = [];
        public Dictionary<HotkeyAction, bool> FallbackMap { get; } = [];
        public int Reregisters { get; private set; }
        public int Suspends { get; private set; }
        public int Resumes { get; private set; }
        public Action<AppSettings>? OnReregister { get; set; }

        public IReadOnlyDictionary<HotkeyAction, Hotkey> Effective => EffectiveMap;
        public IReadOnlyDictionary<HotkeyAction, bool> UsedFallback => FallbackMap;

        public void Reregister(AppSettings s)
        {
            Reregisters++;
            OnReregister?.Invoke(s);
        }

        public void Suspend() => Suspends++;

        public void Resume() => Resumes++;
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

    private sealed class FakePrintScreen : IPrintScreenKey
    {
        public int? Value { get; set; } = 1;
        public bool Fail { get; set; }

        public int? Read() => Value;

        public void Write(int value)
        {
            if (Fail) throw new UnauthorizedAccessException();
            Value = value;
        }
    }

    private static HotkeyRowViewModel Row(SettingsViewModel vm, HotkeyAction action) => vm.HotkeyRows.Single(r => r.Action == action);

    // ---- hotkeys -----------------------------------------------------------------------------------------

    [Fact]
    public void AchtHotkeyZeilen_MitDeutschenBezeichnungenUndAktuellenWerten()
    {
        var vm = Create();

        Assert.Equal(8, vm.HotkeyRows.Count);
        Assert.Equal("Bereich aufnehmen", vm.HotkeyRows[0].Label);
        Assert.Equal("Druck", vm.HotkeyRows[0].Value.ToDisplayString());
    }

    [Fact]
    public void AssignHotkey_Erfolg_WirktSofortUndWirdGespeichert()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.ColorPicker);
        var wanted = new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'C');

        var error = vm.AssignHotkey(row, wanted);

        Assert.Null(error);
        Assert.Equal(wanted, row.Value);
        Assert.Equal(wanted, settings.ColorPicker);
        Assert.Equal(1, saves);
        Assert.Equal(1, hotkeys.Reregisters);
    }

    [Fact]
    public void AssignHotkey_BereitsVonAndererAktionBelegt_WirdAbgelehntMitGrund()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.ColorPicker);
        var before = settings.ColorPicker;

        var error = vm.AssignHotkey(row, settings.CaptureEdit);

        Assert.Equal("bereits belegt durch: Bereich aufnehmen mit Editor", error);
        Assert.Equal(error, row.Note);
        Assert.Equal(before, settings.ColorPicker);
        Assert.Equal(before, row.Value);
        Assert.Equal(0, saves);
        Assert.Equal(0, hotkeys.Reregisters);
    }

    [Fact]
    public void AssignHotkey_Loeschen_SetztAufNichtBelegt()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.CaptureEdit);

        Assert.Null(vm.AssignHotkey(row, Hotkey.None));

        Assert.True(settings.CaptureEdit.IsNone);
        Assert.Equal("nicht belegt", row.Value.ToDisplayString());
        Assert.Equal(1, saves);
    }

    [Fact]
    public void AssignHotkey_UnbelegtMehrfach_IstKeinKonflikt()
    {
        var vm = Create();

        Assert.Null(vm.AssignHotkey(Row(vm, HotkeyAction.CaptureLastRegion), Hotkey.None));
    }

    [Fact]
    public void AssignHotkey_VonWindowsBelegt_BleibtGespeichertUndZeigtRueckfall()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.CaptureQuick);
        hotkeys.OnReregister = _ =>
        {
            hotkeys.EffectiveMap[HotkeyAction.CaptureQuick] = HotkeyPlan.QuickFallback;
            hotkeys.FallbackMap[HotkeyAction.CaptureQuick] = true;
        };
        var wanted = new Hotkey(HotkeyModifiers.None, 0x2C); // Druck: the registration fails, Spruce falls back
        Assert.Null(vm.AssignHotkey(row, new Hotkey(HotkeyModifiers.Win, 'Q')));
        Assert.Null(vm.AssignHotkey(row, wanted));

        Assert.Equal(wanted, settings.CaptureQuick);
        Assert.Equal("von einem anderen Programm belegt; aktiv ist stattdessen: Strg + Umschalt + S", row.Status);
    }

    [Fact]
    public void AssignHotkey_OhneRueckfall_ZeigtNurDieBelegung()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.OpenWorkspace);
        hotkeys.OnReregister = _ => hotkeys.EffectiveMap[HotkeyAction.OpenWorkspace] = Hotkey.None;

        vm.AssignHotkey(row, new Hotkey(HotkeyModifiers.Win, 'W'));

        Assert.Equal("von einem anderen Programm belegt", row.Status);
        Assert.Equal(new Hotkey(HotkeyModifiers.Win, 'W'), settings.OpenWorkspace); // the choice stays stored
    }

    [Fact]
    public void SetRecording_HaeltHotkeysAnUndGibtSieZurueck_NurEinmalProRichtung()
    {
        var vm = Create();

        vm.SetRecording(true);
        vm.SetRecording(true);
        Assert.Equal(1, hotkeys.Suspends);
        Assert.Equal(0, hotkeys.Resumes);

        vm.SetRecording(false);
        vm.SetRecording(false);
        Assert.Equal(1, hotkeys.Resumes);
    }

    [Fact]
    public void SetRecording_LoeschtVeralteteAblehnungen()
    {
        var vm = Create();
        var row = Row(vm, HotkeyAction.ColorPicker);
        vm.AssignHotkey(row, settings.CaptureEdit);
        Assert.NotNull(row.Refusal);

        vm.SetRecording(true);

        Assert.Null(row.Refusal);
    }

    // ---- Arbeitsbereiche ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("Projekt", null)]
    [InlineData("a/b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData(".x", "Der Name darf nicht mit einem Punkt beginnen.")]
    [InlineData("standard", "Diesen Arbeitsbereich gibt es schon.")]
    public void NewWorkspaceProblem_MeldetGruendeAufDeutsch(string typed, string? expected)
    {
        var vm = Create();

        vm.NewWorkspaceName = typed;

        Assert.Equal(expected, vm.NewWorkspaceProblem);
        Assert.Equal(typed.Trim().Length > 0 && expected is null, vm.CanCreateWorkspace);
    }

    [Fact]
    public void CreateWorkspace_LegtVerzeichnisAnUndLeertDasFeld_AktiviertAberNicht()
    {
        var vm = Create();
        vm.NewWorkspaceName = " Kunde A ";

        vm.CreateWorkspaceCommand.Execute(null);

        Assert.True(Directory.Exists(layout.WorkspaceDir("Kunde A")));
        Assert.Equal("", vm.NewWorkspaceName);
        Assert.Contains(vm.Workspaces, w => w.Name == "Kunde A" && !w.IsActive);
        Assert.Empty(activated);
    }

    [Fact]
    public void ActivateWorkspace_RuftDieUmschaltungAufUndMarkiertDenAktiven()
    {
        WorkspaceRegistry.Create(layout, "Zwei");
        var vm = Create();

        vm.Workspaces.Single(w => w.Name == "Zwei").ActivateCommand.Execute(null);

        Assert.Equal(["Zwei"], activated);
        Assert.True(vm.Workspaces.Single(w => w.Name == "Zwei").IsActive);
        Assert.False(vm.Workspaces.Single(w => w.Name == "Standard").IsActive);
    }

    [Fact]
    public void ActivateWorkspace_Fehler_GehtInDieInlineMeldung()
    {
        var vm = new SettingsViewModel(new SettingsEnvironment(
            layout, settings, () => { }, hotkeys, new AutostartService(runKey), null, printScreen,
            _ => throw new IOException("kaputt"), _ => { }, "1"));
        WorkspaceRegistry.Create(layout, "Zwei");
        vm.ReloadWorkspaces();

        vm.Workspaces.Single(w => w.Name == "Zwei").ActivateCommand.Execute(null);

        Assert.Equal("Der Arbeitsbereich konnte nicht aktiviert werden – Details in spruce.log", vm.WorkspaceMessage);
        Assert.Equal("Standard", settings.ActiveWorkspace);
    }

    [Fact]
    public void RevealCommand_OeffnetDasArbeitsbereichsverzeichnis()
    {
        var vm = Create();

        vm.Workspaces.Single(w => w.Name == "Standard").RevealCommand.Execute(null);

        Assert.Equal([layout.WorkspaceDir("Standard")], revealed);
    }

    // ---- Darstellung -------------------------------------------------------------------------------------

    [Theory]
    [InlineData("#1a73e8", "#1A73E8")]
    [InlineData("1a73e8", "#1A73E8")]
    [InlineData(" #FFFFFF ", "#FFFFFF")]
    public void DefaultColor_NimmtGueltigeFarbenAnUndSpeichertSpaeter(string typed, string expected)
    {
        var vm = Create();
        var raised = 0;
        void Handler() => raised++;
        SettingsEvents.AnnotationDefaultsChanged += Handler;
        try
        {
            vm.DefaultColor = typed;
        }
        finally
        {
            SettingsEvents.AnnotationDefaultsChanged -= Handler;
        }

        Assert.Equal(expected, settings.DefaultAnnotationColor);
        Assert.Equal(1, raised);
        Assert.Equal(0, saves); // debounced
        vm.FlushSettings();
        Assert.Equal(1, saves);
    }

    [Fact]
    public void DefaultColor_Ungueltig_BleibtUnveraendertMitHinweis()
    {
        var vm = Create();

        vm.DefaultColor = "#12";

        Assert.Equal("#1F5C3A", settings.DefaultAnnotationColor);
        Assert.Equal("Farbe bitte als #RRGGBB angeben.", vm.ColorMessage);
    }

    [Fact]
    public void DefaultStrokeWidth_WirdBegrenztUndMeldetDenAnderenFenstern()
    {
        var vm = Create();
        var raised = 0;
        void Handler() => raised++;
        SettingsEvents.AnnotationDefaultsChanged += Handler;
        try
        {
            vm.DefaultStrokeWidth = 99;
        }
        finally
        {
            SettingsEvents.AnnotationDefaultsChanged -= Handler;
        }

        Assert.Equal(40, settings.DefaultStrokeWidth);
        Assert.Equal("40 px", vm.DefaultStrokeWidthText);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Vorschaugroesse_SetztGroesseUndPixelUndMeldetSie()
    {
        var vm = Create();
        var raised = 0;
        void Handler() => raised++;
        SettingsEvents.ThumbnailSizeChanged += Handler;
        try
        {
            vm.SetThumbnailCommand.Execute(ThumbnailSize.Large);
        }
        finally
        {
            SettingsEvents.ThumbnailSizeChanged -= Handler;
        }

        Assert.Equal(ThumbnailSize.Large, settings.ThumbnailSize);
        Assert.Equal(260, settings.ThumbnailPixels);
        Assert.Equal(1, raised);
        Assert.Equal(["Groß"], vm.ThumbnailChoices.Where(c => c.IsActive).Select(c => c.Label));
    }

    [Fact]
    public void Verzoegerung_WirdBegrenztUndErstVerzoegertGespeichert()
    {
        var vm = Create();

        vm.CaptureDelaySeconds = 120;

        Assert.Equal(30, settings.CaptureDelaySeconds);
        Assert.Equal(0, saves);
        vm.FlushSettings();
        Assert.Equal(1, saves);
    }

    [Fact]
    public void Speicherfehler_GehtInDieInlineMeldung_NichtInEinenDialog()
    {
        var vm = new SettingsViewModel(new SettingsEnvironment(
            layout, settings, () => throw new IOException("voll"), hotkeys, new AutostartService(runKey), null, printScreen,
            _ => { }, _ => { }, "1"));

        vm.CaptureMouseCursor = true;

        Assert.Equal("Die Einstellungen konnten nicht gespeichert werden – Details in spruce.log", vm.SaveError);
    }

    // ---- System ------------------------------------------------------------------------------------------

    [Fact]
    public void Autostart_AnUndAus_SchreibtUndLoeschtDenEintrag()
    {
        var vm = Create();

        vm.Autostart = true;
        Assert.Equal("\"C:\\Tools\\Spruce.exe\"", runKey.Value);
        Assert.True(settings.Autostart);

        vm.Autostart = false;
        Assert.Null(runKey.Value);
        Assert.False(settings.Autostart);
        Assert.Equal(2, saves);
    }

    [Fact]
    public void Autostart_Fehler_MachtDenHakenRueckgaengigMitHinweis()
    {
        runKey.Fail = true;
        var vm = Create();

        vm.Autostart = true;

        Assert.False(vm.Autostart);
        Assert.False(settings.Autostart);
        Assert.Equal("Autostart konnte nicht geändert werden – Details in spruce.log", vm.AutostartMessage);
    }

    [Fact]
    public void Autostart_OhneExePfad_WirdAbgelehnt()
    {
        var vm = Create(exePath: null);

        vm.Autostart = true;

        Assert.False(vm.Autostart);
        Assert.Null(runKey.Value);
    }

    [Fact]
    public void ClaimPrintScreen_SchreibtNull_RegistriertNeuUndMeldetDasErgebnis()
    {
        var vm = Create();
        Assert.False(vm.ClaimPrintScreen); // Windows holds the key (value 1)
        hotkeys.OnReregister = s =>
        {
            foreach (var action in Enum.GetValues<HotkeyAction>()) hotkeys.EffectiveMap[action] = HotkeyBindings.Get(s, action); // everything registers
        };

        vm.ClaimPrintScreen = true;

        Assert.Equal(0, printScreen.Value);
        Assert.Equal(1, hotkeys.Reregisters);
        Assert.Equal("Die Druck-Taste ist jetzt für Spruce registriert.", vm.PrintScreenMessage);
    }

    [Fact]
    public void ClaimPrintScreen_WindowsHaeltDieTasteNoch_SagtEsInline()
    {
        var vm = Create();
        hotkeys.OnReregister = _ =>
        {
            hotkeys.EffectiveMap[HotkeyAction.CaptureQuick] = HotkeyPlan.QuickFallback;
            hotkeys.FallbackMap[HotkeyAction.CaptureQuick] = true;
        };

        vm.ClaimPrintScreen = true;

        Assert.Equal("Windows hält die Taste noch fest; solange gilt die Ersatzkombination.", vm.PrintScreenMessage);
    }

    [Fact]
    public void ClaimPrintScreen_Zurueckgeben_SchreibtEins()
    {
        printScreen.Value = 0;
        var vm = Create();
        Assert.True(vm.ClaimPrintScreen);

        vm.ClaimPrintScreen = false;

        Assert.Equal(1, printScreen.Value);
        Assert.Equal("Die Druck-Taste gehört wieder Windows.", vm.PrintScreenMessage);
    }

    [Fact]
    public void ClaimPrintScreen_RegistryFehler_MachtDenHakenRueckgaengig()
    {
        printScreen.Fail = true;
        var vm = Create();

        vm.ClaimPrintScreen = true;

        Assert.False(vm.ClaimPrintScreen);
        Assert.Equal(1, printScreen.Value);
        Assert.Equal(0, hotkeys.Reregisters);
        Assert.Equal("Die Windows-Einstellung konnte nicht geändert werden – Details in spruce.log", vm.PrintScreenMessage);
    }

    [Fact]
    public void System_ZeigtDatenordnerUndVersion()
    {
        var vm = Create();

        Assert.Equal(layout.DataRoot, vm.DataFolder);
        Assert.Equal("Version 1.2.3", vm.VersionText);
        vm.OpenDataFolderCommand.Execute(null);
        Assert.Equal([layout.DataRoot], revealed);
    }
}

public sealed class HotkeyBoxTests
{
    private static void OnSta(Action body)
    {
        Exception? failure = null;
        var thread = new System.Threading.Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [Fact]
    public void ZeigtDenWertDeutsch_UndInDerAufnahmeDieAufforderung() => OnSta(() =>
    {
        var box = new HotkeyBox { Value = new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'S') };
        Assert.Equal("Strg + Umschalt + S", box.DisplayText);

        box.StartRecording();
        Assert.True(box.IsRecording);
        Assert.Equal("Tastenkombination drücken …", box.DisplayText);

        box.CancelRecording();
        Assert.False(box.IsRecording);
        Assert.Equal("Strg + Umschalt + S", box.DisplayText);
    });

    [Fact]
    public void MeldetBeginnUndEndeDerAufnahme_GenauEinmalProRichtung() => OnSta(() =>
    {
        var box = new HotkeyBox();
        var states = new System.Collections.Generic.List<bool>();
        box.RecordingChanged += (_, _) => states.Add(box.IsRecording);

        box.StartRecording();
        box.StartRecording();
        box.CancelRecording();
        box.CancelRecording();

        Assert.Equal([true, false], states);
        Assert.Equal("nicht belegt", box.DisplayText);
    });
}
