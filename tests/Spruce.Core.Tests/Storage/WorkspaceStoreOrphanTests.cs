using System.Globalization;
using Spruce.Core.Annotations;
using Spruce.Core.Storage;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Storage;

/// <summary>
/// Left-overs of captures whose PNG was removed outside Spruce (Explorer): the original and sidecar must not stay in the
/// hidden folder for ever, and a new capture must never pick them up as its own annotations.
/// </summary>
public sealed class WorkspaceStoreOrphanTests : IDisposable
{
    private const string Ws = "Standard";
    private readonly string root = TempDirectory.NewPath("spruce-orphan");

    public WorkspaceStoreOrphanTests() => Directory.CreateDirectory(root);

    public void Dispose() => TempDirectory.Delete(root);

    private PathLayout Layout => new(root);

    private static DateTimeOffset At(string local) =>
        new(DateTime.ParseExact(local, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None));

    /// <summary>A capture with original, sidecar and thumbnail, i.e. every file Spruce keeps for it.</summary>
    private string Edited(WorkspaceStore store, string time)
    {
        var id = store.Add(White(40, 30), At(time));
        var doc = store.GetOrCreateSidecar(id);
        doc.Objects.Add(new RectObject { Id = "r1", Bounds = new Spruce.Core.Geometry.Rect(5, 5, 10, 10), Color = "#1F5C3A" });
        using var flat = White(40, 30);
        store.SaveEdited(id, doc, flat);
        Assert.NotNull(store.ThumbnailPath(id));
        return id;
    }

    private sealed class RecordingRemover : IFileRemover
    {
        public List<string> Removed { get; } = [];

        public void Remove(string path)
        {
            Removed.Add(Path.GetFileName(path));
            File.Delete(path);
        }
    }

    [Fact]
    public void RemoveOrphans_RaeumtNachImExplorerGeloeschtemPngAuf()
    {
        var remover = new RecordingRemover();
        var store = new WorkspaceStore(Layout, Ws, remover);
        var id = Edited(store, "2026-12-03 10:00:00");
        File.Delete(Layout.ImagePath(Ws, id)); // the user deleted the picture in Explorer

        var cleared = store.RemoveOrphans();

        Assert.Equal([id], cleared);
        Assert.False(File.Exists(Layout.SidecarPath(Ws, id)));
        Assert.False(File.Exists(Layout.OriginalPath(Ws, id)));
        Assert.False(File.Exists(Layout.ThumbPath(Ws, id)));
        // original and sidecar go through the remover (the app: Recycle Bin), the thumbnail is only a cache
        Assert.Equal([$"{id}.json", $"{id}.src.png"], remover.Removed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RemoveOrphans_LaesstVollstaendigeAufnahmenUnberuehrt()
    {
        var remover = new RecordingRemover();
        var store = new WorkspaceStore(Layout, Ws, remover);
        var id = Edited(store, "2026-12-03 10:00:00");
        var plain = store.Add(White(10, 10), At("2026-12-03 10:00:01"));

        Assert.Empty(store.RemoveOrphans());

        Assert.Empty(remover.Removed);
        Assert.True(File.Exists(Layout.SidecarPath(Ws, id)));
        Assert.True(File.Exists(Layout.OriginalPath(Ws, id)));
        Assert.True(File.Exists(Layout.ThumbPath(Ws, id)));
        Assert.True(File.Exists(Layout.ImagePath(Ws, plain)));
    }

    [Fact]
    public void RemoveOrphans_RaeumtAuchNachUmbenennenImExplorerAuf()
    {
        var store = new WorkspaceStore(Layout, Ws);
        var id = Edited(store, "2026-12-03 10:00:00");
        File.Move(Layout.ImagePath(Ws, id), Layout.ImagePath(Ws, "Anmeldung"));

        Assert.Equal([id], store.RemoveOrphans());

        Assert.True(File.Exists(Layout.ImagePath(Ws, "Anmeldung"))); // the picture itself is never touched
        Assert.False(File.Exists(Layout.SidecarPath(Ws, id)));
    }

    [Fact]
    public void RemoveOrphans_FasstFremdeUndTemporaereDateienNichtAn()
    {
        var store = new WorkspaceStore(Layout, Ws);
        Layout.EnsureWorkspace(Ws);
        var sidecars = Layout.SidecarDir(Ws);
        var foreign = Path.Combine(sidecars, "notiz.txt");
        var temp = Path.Combine(sidecars, ".2026-12-03_10h00_00.json.0123456789abcdef.tmp");
        File.WriteAllText(foreign, "x");
        File.WriteAllText(temp, "x");

        Assert.Empty(store.RemoveOrphans());

        Assert.True(File.Exists(foreign));
        Assert.True(File.Exists(temp));
    }

    [Fact]
    public void RemoveOrphans_ErkenntIdsMitPunkt()
    {
        // "Schritt.src" is a valid name; its original is "Schritt.src.src.png" and must be matched as id "Schritt.src"
        var store = new WorkspaceStore(Layout, Ws);
        var id = Edited(store, "2026-12-03 10:00:00");
        store.Rename(id, "Schritt.src");

        Assert.Empty(store.RemoveOrphans());
        Assert.True(File.Exists(Layout.OriginalPath(Ws, "Schritt.src")));

        File.Delete(Layout.ImagePath(Ws, "Schritt.src"));
        Assert.Equal(["Schritt.src"], store.RemoveOrphans());
        Assert.False(File.Exists(Layout.OriginalPath(Ws, "Schritt.src")));
    }

    [Fact]
    public void RemoveOrphans_OhneArbeitsbereichsordner_GibtLeereListe()
    {
        Assert.Empty(new WorkspaceStore(Layout, "Fehlt").RemoveOrphans());
        Assert.False(Directory.Exists(Layout.WorkspaceDir("Fehlt")));
    }

    [Fact]
    public void Add_UebernimmtNieEinVerwaistesSidecar()
    {
        var store = new WorkspaceStore(Layout, Ws);
        var old = Edited(store, "2026-12-03 10:00:00");
        File.Delete(Layout.ImagePath(Ws, old)); // orphaned sidecar and original under this id

        var id = store.Add(White(10, 10), At("2026-12-03 10:00:00"));

        Assert.Equal($"{old}_2", id);
        Assert.Empty(store.GetOrCreateSidecar(id).Objects); // a fresh document, not the old rectangle
    }

    [Fact]
    public void Add_VerwirftFremdeVorschauUnterDemNeuenNamen()
    {
        var store = new WorkspaceStore(Layout, Ws);
        Layout.EnsureWorkspace(Ws);
        var id = CaptureId.FromTimestamp(At("2026-12-03 10:00:00"));
        var stale = Layout.ThumbPath(Ws, id);
        File.WriteAllText(stale, "not a picture of the new capture");

        Assert.Equal(id, store.Add(White(10, 10), At("2026-12-03 10:00:00")));
        Assert.False(File.Exists(stale));
    }
}
