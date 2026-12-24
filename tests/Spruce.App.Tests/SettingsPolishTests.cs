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

internal static class Sta
{
    public static void Run(Action body)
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
}

public sealed class SettingsPolishTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-polish");
    private readonly PathLayout layout;
    private readonly AppSettings settings = new();
    private readonly FakeHotkeys hotkeys = new();
    private readonly FakeRunKey runKey = new();
    private readonly FakePrintScreen printScreen = new();
    private int saves;

    public SettingsPolishTests()
    {
        layout = new PathLayout(root);
        layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
    }

    public void Dispose()
    {
        TempDirectory.Delete(root);
    }

    private SettingsViewModel Create(Action<Action>? post = null) => new(new SettingsEnvironment(
        layout, settings, () => saves++, hotkeys, new AutostartService(runKey), @"C:\Tools\Spruce.exe", printScreen,
        _ => { }, _ => { }, "1.0", post));

    private sealed class FakeHotkeys : IHotkeyHost
    {
        public Dictionary<HotkeyAction, Hotkey> EffectiveMap { get; } = [];
        public Dictionary<HotkeyAction, bool> FallbackMap { get; } = [];
        public int Resumes { get; private set; }

        public IReadOnlyDictionary<HotkeyAction, Hotkey> Effective => EffectiveMap;
        public IReadOnlyDictionary<HotkeyAction, bool> UsedFallback => FallbackMap;

        public void Reregister(AppSettings s) { }

        public void Suspend() { }

        public void Resume() => Resumes++;
    }

    private sealed class FakeRunKey : IRunKey
    {
        public string? Read(string name) => null;

        public void Write(string name, string value) => throw new UnauthorizedAccessException();

        public void Delete(string name) { }
    }

    private sealed class FakePrintScreen : IPrintScreenKey
    {
        public int? Read() => 1;

        public void Write(int value) => throw new UnauthorizedAccessException();
    }

    [Fact]
    public void AssignHotkey_VomEigenenRueckfallBelegt_NenntDieHaltendeAktion()
    {
        var vm = Create();
        hotkeys.EffectiveMap[HotkeyAction.CaptureQuick] = HotkeyPlan.QuickFallback;
        hotkeys.FallbackMap[HotkeyAction.CaptureQuick] = true;
        var row = vm.HotkeyRows.Single(r => r.Action == HotkeyAction.ColorPicker);

        var error = vm.AssignHotkey(row, HotkeyPlan.QuickFallback);

        Assert.Equal("derzeit als Ersatz belegt durch: Bereich aufnehmen", error);
        Assert.Equal(error, row.Note);
        Assert.True(settings.ColorPicker.IsNone);
        Assert.Equal(0, saves);
    }

    [Fact]
    public void FehlgeschlagenerSetter_MeldetDieKorrekturErstSpaeter()
    {
        var queue = new List<Action>();
        var vm = Create(queue.Add);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Autostart = true;

        Assert.DoesNotContain(nameof(SettingsViewModel.Autostart), changed); // not inside the binding update itself
        Assert.Single(queue);
        queue[0]();
        Assert.Contains(nameof(SettingsViewModel.Autostart), changed);
    }

    [Fact]
    public void FehlgeschlagenerSetter_FarbeUndDruckTaste_WerdenAuchVerzoegert()
    {
        var queue = new List<Action>();
        var vm = Create(queue.Add);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.DefaultColor = "zzz";
        vm.ClaimPrintScreen = true;

        Assert.DoesNotContain(nameof(SettingsViewModel.DefaultColor), changed);
        Assert.DoesNotContain(nameof(SettingsViewModel.ClaimPrintScreen), changed);
        Assert.Equal(2, queue.Count);
        foreach (var action in queue) action();
        Assert.Contains(nameof(SettingsViewModel.DefaultColor), changed);
        Assert.Contains(nameof(SettingsViewModel.ClaimPrintScreen), changed);
    }

    [Fact]
    public void AssignHotkey_WaehrendDerAufnahme_ZeigtKeinenVeraltetenStatus()
    {
        var vm = Create();
        var row = vm.HotkeyRows.Single(r => r.Action == HotkeyAction.OpenWorkspace);
        var wanted = new Hotkey(HotkeyModifiers.Win, 'W');

        vm.SetRecording(true);
        vm.AssignHotkey(row, wanted); // Effective still says "nothing registered": stale while suspended
        Assert.Null(row.Status);

        hotkeys.EffectiveMap[HotkeyAction.OpenWorkspace] = wanted; // what Resume() registers
        vm.SetRecording(false);
        Assert.Null(row.Status);
        Assert.Equal(1, hotkeys.Resumes);
    }

    [Fact]
    public void NachResume_ZeigtDerStatusWasWirklichRegistriertWurde()
    {
        var vm = Create();
        var row = vm.HotkeyRows.Single(r => r.Action == HotkeyAction.OpenWorkspace);

        vm.SetRecording(true);
        vm.AssignHotkey(row, new Hotkey(HotkeyModifiers.Win, 'W'));
        vm.SetRecording(false); // Windows refused it: Effective has nothing

        Assert.Equal("von einem anderen Programm belegt", row.Status);
    }
}

public sealed class HotkeyBoxKeyTests
{
    private static readonly Hotkey Old = new(HotkeyModifiers.Ctrl, 'K');

    private static (HotkeyBox Box, List<Hotkey> Recorded) Recording()
    {
        var box = new HotkeyBox { Value = Old };
        var recorded = new List<Hotkey>();
        box.Recorded += (_, e) => recorded.Add(e.Hotkey);
        box.StartRecording();
        return (box, recorded);
    }

    [Fact]
    public void Esc_BrichtAbUndBehaeltDenAltenWert() => Sta.Run(() =>
    {
        var (box, recorded) = Recording();
        box.HandleKey(Key.Escape, ModifierKeys.None);
        Assert.False(box.IsRecording);
        Assert.Empty(recorded);
        Assert.Equal(Old, box.Value);
    });

    [Theory]
    [InlineData(Key.Delete)]
    [InlineData(Key.Back)]
    public void EntfUndRuecktaste_LoeschenDieBelegung(Key key) => Sta.Run(() =>
    {
        var (box, recorded) = Recording();
        box.HandleKey(key, ModifierKeys.None);
        Assert.False(box.IsRecording);
        Assert.Equal([Hotkey.None], recorded);
    });

    [Fact]
    public void EinzelnerModifikator_WartetWeiter() => Sta.Run(() =>
    {
        var (box, recorded) = Recording();
        box.HandleKey(Key.LeftCtrl, ModifierKeys.Control);
        Assert.True(box.IsRecording);
        Assert.Empty(recorded);
    });

    [Fact]
    public void NichtMoeglicheTaste_ZeigtHinweisUndWartetWeiter() => Sta.Run(() =>
    {
        var (box, recorded) = Recording();
        box.HandleKey(Key.NumPad0, ModifierKeys.None);
        Assert.True(box.IsRecording);
        Assert.Empty(recorded);
        Assert.Equal("Diese Taste ist nicht möglich.", box.DisplayText);
    });

    [Fact]
    public void Taste_WirdAufgenommenUndBeendetDieAufnahme() => Sta.Run(() =>
    {
        var (box, recorded) = Recording();
        box.HandleKey(Key.S, ModifierKeys.Control | ModifierKeys.Shift);
        Assert.False(box.IsRecording);
        Assert.Equal([new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'S')], recorded);
        Assert.Equal(Old, box.Value); // the owner changes the value, not the box
    });

    [Fact]
    public void Commit_BeendetDieAufnahmeAuchBeiAblehnungOderAusnahme() => Sta.Run(() =>
    {
        var refusing = new HotkeyBox();
        refusing.Recorded += (_, e) => e.Accepted = false;
        refusing.StartRecording();
        refusing.HandleKey(Key.A, ModifierKeys.None);
        Assert.False(refusing.IsRecording);

        var thrower = new HotkeyBox();
        thrower.Recorded += (_, _) => throw new InvalidOperationException("boom");
        thrower.StartRecording();
        Assert.ThrowsAny<Exception>(() => thrower.HandleKey(Key.A, ModifierKeys.None));
        Assert.False(thrower.IsRecording);
    });

    [Fact]
    public void OhneAufnahme_IgnorierenTastenDruecke() => Sta.Run(() =>
    {
        var box = new HotkeyBox { Value = Old };
        var recorded = new List<Hotkey>();
        box.Recorded += (_, e) => recorded.Add(e.Hotkey);
        box.HandleKey(Key.A, ModifierKeys.None);
        Assert.Empty(recorded);
    });
}

public sealed class HotkeyServiceStateTests
{
    private sealed class FakeRegistrar : IHotkeyRegistrar
    {
        public List<(HotkeyAction Action, Hotkey Hotkey)> Registered { get; } = [];
        public int UnregisterAlls { get; private set; }
        public bool Refuse { get; set; }
        public bool ThrowOnUnregister { get; set; }

        public event Action<HotkeyAction>? Pressed { add { } remove { } }

        public bool TryRegister(HotkeyAction action, Hotkey hotkey, out int error)
        {
            error = Refuse ? 1409 : 0;
            if (Refuse) return false;
            Registered.RemoveAll(r => r.Action == action);
            if (!hotkey.IsNone) Registered.Add((action, hotkey));
            return true;
        }

        public void UnregisterAll()
        {
            UnregisterAlls++;
            if (ThrowOnUnregister) throw new InvalidOperationException("boom");
            Registered.Clear();
        }

        public void Dispose() { }
    }

    [Fact]
    public void SuspendUndResume_SindIdempotentUndStellenDieHotkeysWiederHer()
    {
        var registrar = new FakeRegistrar();
        var service = new HotkeyService(registrar);
        service.Reregister(new AppSettings());
        Assert.Equal(4, registrar.Registered.Count);

        service.Suspend();
        service.Suspend();
        Assert.Empty(registrar.Registered);
        Assert.Equal(2, registrar.UnregisterAlls); // Reregister + one Suspend

        service.Resume();
        service.Resume();
        Assert.Equal(4, registrar.Registered.Count);
    }

    [Fact]
    public void ReregisterWaehrendSuspend_WirdErstBeiResumeAngewendet()
    {
        var registrar = new FakeRegistrar();
        var service = new HotkeyService(registrar);
        service.Reregister(new AppSettings());
        service.Suspend();

        var changed = new AppSettings
        {
            CaptureQuick = Hotkey.None,
            CaptureEdit = Hotkey.None,
            CaptureActiveWindow = Hotkey.None,
            CaptureFullScreen = Hotkey.None,
            ColorPicker = new Hotkey(HotkeyModifiers.Ctrl, 'Y'),
        };
        service.Reregister(changed);
        Assert.Empty(registrar.Registered);

        service.Resume();
        Assert.Equal([(HotkeyAction.ColorPicker, changed.ColorPicker)], registrar.Registered);
    }

    [Fact]
    public void ResumeOhneEinstellungen_TutNichts()
    {
        var registrar = new FakeRegistrar();
        var service = new HotkeyService(registrar);
        service.Suspend();
        service.Resume();
        Assert.Empty(registrar.Registered);
    }

    [Fact]
    public void WirftSuspend_BleibtDerDienstBenutzbar()
    {
        var registrar = new FakeRegistrar { ThrowOnUnregister = true };
        var service = new HotkeyService(registrar);

        Assert.Throws<InvalidOperationException>(service.Suspend);
        registrar.ThrowOnUnregister = false;
        service.Resume();
        service.Reregister(new AppSettings());
        Assert.Equal(4, registrar.Registered.Count);
    }

    [Fact]
    public void WirftResume_BleibtKeinSuspendZurueck()
    {
        var registrar = new FakeRegistrar();
        var service = new HotkeyService(registrar);
        service.Reregister(new AppSettings());
        service.Suspend();
        registrar.ThrowOnUnregister = true;

        Assert.Throws<InvalidOperationException>(service.Resume);
        registrar.ThrowOnUnregister = false;
        service.Reregister(new AppSettings()); // registers at once: the service is no longer suspended
        Assert.Equal(4, registrar.Registered.Count);
    }

    [Fact]
    public void VerweigertWindowsAlles_BleibtNichtsAktivOhneAusnahme()
    {
        var registrar = new FakeRegistrar { Refuse = true };
        var service = new HotkeyService(registrar);

        service.Reregister(new AppSettings());

        Assert.True(service.Effective[HotkeyAction.CaptureQuick].IsNone);
    }
}
