using System.Globalization;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Storage;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Storage;

/// <summary>
/// Duplicating a capture: two variants of one screenshot (e.g. different menu entries highlighted) without touching the
/// first one and without taking a second screenshot.
/// </summary>
public sealed class WorkspaceStoreDuplicateTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-dup");

    public WorkspaceStoreDuplicateTests() => Directory.CreateDirectory(root);

    public void Dispose() => TempDirectory.Delete(root);

    private PathLayout Layout => new(root);

    private WorkspaceStore Store() => new(Layout, "Standard");

    private static DateTimeOffset At(string local) =>
        new(DateTime.ParseExact(local, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None));

    private string Edited(WorkspaceStore store)
    {
        var id = store.Add(White(40, 30), At("2026-11-20 09:43:46"));
        var doc = store.GetOrCreateSidecar(id);
        doc.Objects.Add(new RectObject { Id = "r1", Bounds = new Spruce.Core.Geometry.Rect(5, 5, 10, 10), Color = "#1F5C3A" });
        using var flat = White(40, 30);
        store.SaveEdited(id, doc, flat);
        return id;
    }

    [Fact]
    public void UnbearbeiteteAufnahme_KopieHatNurDasBild()
    {
        var store = Store();
        var id = store.Add(White(10, 10), At("2026-11-20 09:43:46"));

        var copy = store.Duplicate(id);

        Assert.Equal("2026-11-20_09h43_46_2", copy);
        Assert.Equal(File.ReadAllBytes(Layout.ImagePath("Standard", id)), File.ReadAllBytes(Layout.ImagePath("Standard", copy)));
        Assert.False(File.Exists(Layout.SidecarPath("Standard", copy)));
    }

    [Fact]
    public void BearbeiteteAufnahme_KopieBleibtVollEditierbar()
    {
        var store = Store();
        var id = Edited(store);

        var copy = store.Duplicate(id);

        Assert.True(File.Exists(Layout.OriginalPath("Standard", copy)));
        var doc = store.GetOrCreateSidecar(copy);
        Assert.Equal(Path.GetFileName(Layout.OriginalPath("Standard", copy)), doc.Source);
        var rect = Assert.IsType<RectObject>(Assert.Single(doc.Objects));
        Assert.Equal("r1", rect.Id);
        Assert.Equal(File.ReadAllBytes(Layout.OriginalPath("Standard", id)), File.ReadAllBytes(Layout.OriginalPath("Standard", copy)));
    }

    [Fact]
    public void KopieBearbeiten_LaesstDasOriginalUnveraendert()
    {
        var store = Store();
        var id = Edited(store);
        var copy = store.Duplicate(id);
        var originalJson = File.ReadAllText(Layout.SidecarPath("Standard", id));
        var originalPng = File.ReadAllBytes(Layout.ImagePath("Standard", id));

        var doc = store.GetOrCreateSidecar(copy);
        doc.Objects.Clear();
        using var other = White(40, 30);
        other.Erase(SKColors.Black);
        store.SaveEdited(copy, doc, other);

        Assert.Equal(originalJson, File.ReadAllText(Layout.SidecarPath("Standard", id)));
        Assert.Equal(originalPng, File.ReadAllBytes(Layout.ImagePath("Standard", id)));
    }

    [Fact]
    public void ZweiKopien_BekommenEigeneNamen()
    {
        var store = Store();
        var id = store.Add(White(10, 10), At("2026-11-20 09:43:46"));

        var first = store.Duplicate(id);
        var second = store.Duplicate(id);

        Assert.Equal("2026-11-20_09h43_46_2", first);
        Assert.Equal("2026-11-20_09h43_46_3", second);
    }

    [Fact]
    public void KopieEinerKopie_ZaehltWeiter()
    {
        var store = Store();
        var id = store.Add(White(10, 10), At("2026-11-20 09:43:46"));
        var first = store.Duplicate(id);

        Assert.Equal("2026-11-20_09h43_46_3", store.Duplicate(first));
    }

    [Fact]
    public void KopieErscheintInDerListeDirektNebenDemOriginal()
    {
        var store = Store();
        store.Add(White(10, 10), At("2026-11-20 08:00:00"));
        var id = store.Add(White(10, 10), At("2026-11-20 09:43:46"));
        store.Add(White(10, 10), At("2026-11-20 10:00:00"));

        var copy = store.Duplicate(id);

        var ids = store.List().Select(i => i.Id).ToList();
        Assert.Equal(ids.IndexOf(id) - 1, ids.IndexOf(copy)); // newest first: the copy right before its original
    }

    [Fact]
    public void UnlesbareAnnotationsdatei_WirdUnveraendertMitkopiert()
    {
        var store = Store();
        var id = Edited(store);
        File.WriteAllText(Layout.SidecarPath("Standard", id), """{"format":99,"objects":[]}""");

        var copy = store.Duplicate(id);

        Assert.Equal(File.ReadAllText(Layout.SidecarPath("Standard", id)), File.ReadAllText(Layout.SidecarPath("Standard", copy)));
    }

    [Fact]
    public void FehlendeAufnahme_Wirft_UndHinterlaesstNichts()
    {
        var store = Store();
        Layout.EnsureWorkspace("Standard");

        Assert.Throws<FileNotFoundException>(() => store.Duplicate("2026-11-20_09h43_46"));
        Assert.Empty(Directory.GetFiles(Layout.WorkspaceDir("Standard"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void FehlerBeimKopieren_RaeumtDieHalbeKopieWiederAuf()
    {
        var store = Store();
        var id = Edited(store);
        var blocked = Layout.ImagePath("Standard", id + "_2");
        Directory.CreateDirectory(blocked); // a folder with the PNG's name: the last write fails

        Assert.ThrowsAny<Exception>(() => store.Duplicate(id)); // Windows reports a folder in the way as access denied

        Assert.False(File.Exists(Layout.SidecarPath("Standard", id + "_2")));
        Assert.False(File.Exists(Layout.OriginalPath("Standard", id + "_2")));
    }
}
