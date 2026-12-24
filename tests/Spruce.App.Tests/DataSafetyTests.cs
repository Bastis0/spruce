using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.App.Capture;
using Spruce.App.Editor;
using Spruce.App.Editor.Tools;
using Spruce.App.Workspace;
using Spruce.Core.Editing;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Tests;

/// <summary>The capture flow's decision after save and copy (A1).</summary>
public sealed class CaptureConclusionTests
{
    [Fact]
    public void GespeichertUndKopiert_OhneEditor_MeldetKopiert()
    {
        var (open, message) = CaptureFlow.Conclude(saved: true, copied: true, openEditor: false);
        Assert.False(open);
        Assert.Equal("Aufnahme kopiert", message);
    }

    [Fact]
    public void GespeichertMitEditor_OeffnetDenEditorOhneMeldung()
    {
        Assert.Equal((true, (string?)null), CaptureFlow.Conclude(saved: true, copied: true, openEditor: true));
        Assert.Equal((true, (string?)null), CaptureFlow.Conclude(saved: true, copied: false, openEditor: true));
    }

    [Fact]
    public void GespeichertAberNichtKopiert_SagtEs() =>
        Assert.Equal((false, "Aufnahme gespeichert – Zwischenablage nicht verfügbar"), CaptureFlow.Conclude(true, false, false));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NichtGespeichertAberKopiert_SagtEs_UndOeffnetKeinenEditor(bool openEditor) =>
        Assert.Equal((false, "Nicht gespeichert, aber kopiert – Details in spruce.log"), CaptureFlow.Conclude(false, true, openEditor));

    [Fact]
    public void WederGespeichertNochKopiert_MeldetDenFehlschlag() =>
        Assert.Equal((false, "Aufnahme fehlgeschlagen – Details in spruce.log"), CaptureFlow.Conclude(false, false, true));
}

/// <summary>Opening a capture whose sidecar cannot be read (A2).</summary>
public sealed class EditorLoadTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-load");
    private readonly PathLayout layout;
    private readonly WorkspaceStore store;
    private readonly string id;

    public EditorLoadTests()
    {
        layout = new PathLayout(root);
        store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        using var original = new SKBitmap(40, 30);
        id = store.Add(original, DateTimeOffset.Now);
        var doc = store.GetOrCreateSidecar(id);
        using var flattened = new SKBitmap(64, 48); // the edited picture differs from the original (e.g. a frame effect)
        store.SaveEdited(id, doc, flattened);
    }

    public void Dispose()
    {
        TempDirectory.Delete(root);
    }

    private EditorViewModel Load() =>
        EditorViewModel.Load(layout, WorkspaceRegistry.DefaultWorkspace, id, new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));

    [Fact]
    public void UnlesbaresJson_ZeigtDasFertigeBild_NichtDasOriginal()
    {
        File.WriteAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), "{ kaputt");

        using var vm = Load();

        Assert.True(vm.IsReadOnly);
        Assert.Equal(64, vm.ImageWidth); // the flattened workspace PNG, so Copy/Übernehmen hand out the annotated picture
        Assert.Equal("{ kaputt", File.ReadAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id)));
    }

    [Fact]
    public void GesperrtesJson_OeffnetSchreibgeschuetztMitGrund_StattZuScheitern()
    {
        using var locked = new FileStream(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), FileMode.Open, FileAccess.Read, FileShare.None);

        using var vm = Load();

        Assert.True(vm.IsReadOnly);
        Assert.False(string.IsNullOrEmpty(vm.ReadOnlyReason));
        Assert.Equal(64, vm.ImageWidth);
    }
}

/// <summary>Delete and rename in the workspace window: Recycle Bin remover and the open-editor guard (A6, A7).</summary>
public sealed class WorkspaceGuardTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-guard");
    private readonly PathLayout layout;

    public WorkspaceGuardTests()
    {
        layout = new PathLayout(root);
        var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        using var bmp = new SKBitmap(10, 10);
        store.Add(bmp, new DateTimeOffset(2026, 11, 13, 10, 0, 0, TimeSpan.Zero));
        store.Add(bmp, new DateTimeOffset(2026, 11, 13, 11, 0, 0, TimeSpan.Zero));
    }

    public void Dispose()
    {
        TempDirectory.Delete(root);
    }

    private sealed class FakeRemover : IFileRemover
    {
        public List<string> Removed { get; } = [];

        public void Remove(string path)
        {
            Removed.Add(path);
            File.Delete(path);
        }
    }

    /// <summary>Runs async view-model code on an STA thread with a pumping dispatcher, as in the window.</summary>
    private static void OnDispatcher(Func<Task> body) => Sta.Run(() =>
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        var frame = new DispatcherFrame();
        Exception? failure = null;
        dispatcher.BeginInvoke(async () =>
        {
            try { await body(); }
            catch (Exception ex) { failure = ex; }
            finally { frame.Continue = false; }
        });
        Dispatcher.PushFrame(frame);
        dispatcher.InvokeShutdown();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    });

    [Fact]
    public void Duplizieren_LegtKopieNebenDasOriginal_UndWaehltSieAus() => OnDispatcher(async () =>
    {
        var vm = new WorkspaceViewModel(layout, new AppSettings(), () => { }, WorkspaceRegistry.DefaultWorkspace, remover: new FakeRemover());
        await vm.RefreshAsync();
        var before = vm.Items.Count;
        var item = vm.Items[0];
        item.IsSelected = true;

        await vm.DuplicateAsync();

        Assert.Equal(before + 1, vm.Items.Count);
        var copy = Assert.Single(vm.Items, i => i.IsSelected);
        Assert.Equal(item.Id + "_2", copy.Id);
        Assert.False(item.IsSelected);
        Assert.Equal($"Kopie erstellt: \"{copy.Id}\".", vm.Message);
        Assert.True(System.IO.File.Exists(layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, item.Id)));
    });

    [Fact]
    public void Loeschen_GehtUeberDenEntferner_UndSagtPapierkorb() => OnDispatcher(async () =>
    {
        var remover = new FakeRemover();
        var vm = new WorkspaceViewModel(layout, new AppSettings(), () => { }, WorkspaceRegistry.DefaultWorkspace, remover: remover);
        await vm.RefreshAsync();
        var item = vm.Items[0];
        item.IsSelected = true;

        vm.DeleteCommand.Execute(null);
        Assert.Equal("1 Aufnahme in den Papierkorb verschieben?", vm.DeleteQuestion);
        await vm.ConfirmDeleteAsync();

        Assert.Equal([layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, item.Id)], remover.Removed);
        Assert.Equal("1 Aufnahme in den Papierkorb verschoben.", vm.Message);
        Assert.Single(vm.Items);
    });

    [Fact]
    public void ImEditorGeoeffneteAufnahme_WirdWederGeloeschtNochUmbenannt() => OnDispatcher(async () =>
    {
        var remover = new FakeRemover();
        var vm = new WorkspaceViewModel(layout, new AppSettings(), () => { }, WorkspaceRegistry.DefaultWorkspace, remover: remover);
        await vm.RefreshAsync();
        var item = vm.Items[0];
        var openId = item.Id;
        var previous = EditorLauncher.IsOpen;
        EditorLauncher.IsOpen = (workspace, id) => workspace == WorkspaceRegistry.DefaultWorkspace && id == openId;
        try
        {
            item.IsSelected = true;
            vm.DeleteCommand.Execute(null);
            Assert.False(vm.ConfirmingDelete);
            Assert.Contains("ist im Editor geöffnet", vm.Message);

            vm.BeginRename();
            Assert.False(item.IsRenaming);

            item.EditText = "Neu"; // e.g. the rename box was already open when the editor opened
            Assert.False(await vm.CommitRenameAsync(item));
            Assert.Contains("ist im Editor geöffnet", vm.Message);
            Assert.True(File.Exists(layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, openId)));
            Assert.Empty(remover.Removed);
        }
        finally
        {
            EditorLauncher.IsOpen = previous;
        }
    });

    [Fact]
    public void EditorOeffnetSichZwischenFrageUndBestaetigung_NichtsWirdGeloescht() => OnDispatcher(async () =>
    {
        var remover = new FakeRemover();
        var vm = new WorkspaceViewModel(layout, new AppSettings(), () => { }, WorkspaceRegistry.DefaultWorkspace, remover: remover);
        await vm.RefreshAsync();
        var item = vm.Items[0];
        item.IsSelected = true;
        vm.DeleteCommand.Execute(null);
        var previous = EditorLauncher.IsOpen;
        EditorLauncher.IsOpen = (_, id) => id == item.Id;
        try
        {
            await vm.ConfirmDeleteAsync();

            Assert.Empty(remover.Removed);
            Assert.Contains("ist im Editor geöffnet", vm.Message);
        }
        finally
        {
            EditorLauncher.IsOpen = previous;
        }
    });
}

/// <summary>The Recycle-Bin remover is never run in tests (it would fill the real Recycle Bin); its inputs are checked instead (A7).</summary>
public sealed class RecycleBinFileRemoverTests
{
    [Fact]
    public void Flags_PapierkorbOhneRueckfrageOhneFortschrittOhneFehlerdialog() =>
        Assert.Equal(0x0040 | 0x0010 | 0x0004 | 0x0400, (int)RecycleBinFileRemover.Flags);

    [Fact]
    public void Pfadliste_IstAbsolutUndNullTerminiert()
    {
        var list = RecycleBinFileRemover.FromList("x.png");
        Assert.EndsWith("x.png\0", list);
        Assert.True(Path.IsPathFullyQualified(list.TrimEnd('\0')));
    }
}

/// <summary>spruce.log rolls over at about 1 MB and keeps one previous file (D5).</summary>
public sealed class AppLogRolloverTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-log");

    public AppLogRolloverTests() => Directory.CreateDirectory(root);

    public void Dispose() => TempDirectory.Delete(root);

    [Fact]
    public void GrosseDatei_WirdZuPunktEins_DieAeltereFaellt()
    {
        var log = Path.Combine(root, "spruce.log");
        File.WriteAllText(log + ".1", "ganz alt");
        File.WriteAllText(log, new string('x', 2000));

        AppLog.RollIfLarge(log, 1000);

        Assert.False(File.Exists(log));
        Assert.Equal(2000, new FileInfo(log + ".1").Length);
    }

    [Fact]
    public void KleineDatei_BleibtStehen()
    {
        var log = Path.Combine(root, "spruce.log");
        File.WriteAllText(log, "kurz");

        AppLog.RollIfLarge(log, 1000);

        Assert.Equal("kurz", File.ReadAllText(log));
        Assert.False(File.Exists(log + ".1"));
        Assert.Equal(1024 * 1024, AppLog.MaxBytes);
    }

    [Fact]
    public void RolloverScheitert_ZeileWirdTrotzdemAngehaengt()
    {
        var log = Path.Combine(root, "spruce.log");
        File.WriteAllText(log, new string('x', 2000));
        Directory.CreateDirectory(log + ".1"); // spruce.log.1 cannot be replaced (stands in for a file locked by a viewer)

        AppLog.WriteTo(log, "wichtige Zeile", 1000);
        AppLog.WriteTo(log, "spaetere Zeile", 1000);

        var text = File.ReadAllText(log);
        Assert.Contains("wichtige Zeile", text);
        Assert.Contains("spaetere Zeile", text);
    }
}

/// <summary>Our own note stays out of the picture (hide first, then grab); hotkey 2 reports a failed clipboard; read-only wording per cause.</summary>
public sealed class FinalFixTests
{
    [Fact]
    public void GrabScreen_BlendetDenHinweisVorDemGreifenAus()
    {
        var order = new List<string>();

        var result = CaptureFlow.GrabScreen(() => order.Add("hide"), () => { order.Add("grab"); return 42; });

        Assert.Equal(42, result);
        Assert.Equal(["hide", "grab"], order);
    }

    [Fact]
    public void HideNow_OhneAngezeigtenHinweis_IstHarmlos() => Sta.Run(() =>
    {
        using var notifier = new Spruce.App.Tray.ToastNotifier();
        notifier.HideNow();
        Assert.False(notifier.IsShowing);
    });

    [Fact]
    public void EditorNote_NurWennDieZwischenablageFehlschlug()
    {
        Assert.Null(CaptureFlow.EditorNote(copied: true));
        Assert.Equal("Zwischenablage nicht verfügbar – Bild ist gespeichert", CaptureFlow.EditorNote(copied: false));
    }

    [Fact]
    public void LeseGrund_NennenDieRichtigeUrsache()
    {
        var io = new IOException("gesperrt");
        Assert.StartsWith("Die Annotationsdatei ist nicht zugänglich", EditorViewModel.LoadFailureReason(io, sidecarExists: true));
        var created = EditorViewModel.LoadFailureReason(io, sidecarExists: false);
        Assert.StartsWith("Der Spruce-Ordner ist schreibgeschützt oder eine Datei ist gesperrt – Anzeige nur zum Lesen", created);
        Assert.DoesNotContain("Annotationsdatei", created);
    }
}
