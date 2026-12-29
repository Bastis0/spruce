using System.Globalization;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Imaging;
using Spruce.Core.Storage;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Storage;

public sealed class WorkspaceStoreTests : IDisposable
{
    private readonly string _root = TempDirectory.NewPath("spruce-ws");

    public WorkspaceStoreTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        TempDirectory.Delete(_root);
    }

    private PathLayout Layout => new(_root);

    private WorkspaceStore Store(string workspace = "Standard") => new(Layout, workspace);

    private static DateTimeOffset At(string local) =>
        new(DateTime.ParseExact(local, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None));

    private static byte[] Png(SKBitmap bmp) => PngExporter.Encode(bmp);

    [Fact]
    public void Add_LegtNurDasPngAn()
    {
        var id = Store().Add(White(10, 10), At("2026-11-13 14:22:31"));
        Assert.Equal("2026-11-13_14h22_31", id);
        Assert.True(File.Exists(Layout.ImagePath("Standard", id)));
        Assert.False(File.Exists(Layout.SidecarPath("Standard", id)));
        Assert.False(File.Exists(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void AddUndSaveEdited_MitFertigenPngBytes_SchreibenGenauDieseBytes()
    {
        // the capture flow and the editor encode once and reuse the bytes for file and clipboard
        var png = Png(Checkerboard(12, 8, 2));
        var s = Store();
        var id = s.Add(png, At("2026-11-13 14:22:31"));
        Assert.Equal(png, File.ReadAllBytes(Layout.ImagePath("Standard", id)));

        var edited = Png(White(20, 20));
        s.SaveEdited(id, s.GetOrCreateSidecar(id), edited);
        Assert.Equal(edited, File.ReadAllBytes(Layout.ImagePath("Standard", id)));
        Assert.Equal(png, File.ReadAllBytes(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void FromTimestamp_VerwendetLokaleZeitDesUebergebenenWerts()
    {
        var utc = new DateTimeOffset(2026, 11, 13, 12, 0, 0, TimeSpan.Zero);
        var expected = utc.ToLocalTime().ToString("yyyy-MM-dd_HH'h'mm_ss", CultureInfo.InvariantCulture);
        Assert.Equal(expected, CaptureId.FromTimestamp(utc));
    }

    [Fact]
    public void ZweiAufnahmenInDerselbenSekunde_BekommenEigeneNamen()
    {
        var s = Store();
        var t = At("2026-11-13 14:22:31");
        var a = s.Add(White(10, 10), t);
        var b = s.Add(White(10, 10), t);
        var c = s.Add(White(10, 10), t);
        Assert.NotEqual(a, b);
        Assert.Equal("2026-11-13_14h22_31_2", b);
        Assert.Equal("2026-11-13_14h22_31_3", c);
        Assert.True(File.Exists(Layout.ImagePath("Standard", a)));
    }

    [Fact]
    public void MakeUnique_PrueftGegenDieUebergebeneFunktion()
    {
        var taken = new HashSet<string> { "x", "x_2" };
        Assert.Equal("x_3", CaptureId.MakeUnique("x", taken.Contains));
        Assert.Equal("y", CaptureId.MakeUnique("y", taken.Contains));
    }

    [Fact]
    public void GetOrCreateSidecar_LegtOriginalUndJsonAn()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var doc = s.GetOrCreateSidecar(id);
        Assert.Empty(doc.Objects);
        Assert.True(File.Exists(Layout.OriginalPath("Standard", id)));
        Assert.True(File.Exists(Layout.SidecarPath("Standard", id)));
        Assert.True(s.List().Single().HasSidecar);
    }

    [Fact]
    public void GetOrCreateSidecar_ZweimalAufgerufen_UeberschreibtDasOriginalNicht()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        var first = File.ReadAllBytes(Layout.OriginalPath("Standard", id));
        File.WriteAllBytes(Layout.ImagePath("Standard", id), Png(Checkerboard(10, 10, 2)));
        s.GetOrCreateSidecar(id);
        Assert.Equal(first, File.ReadAllBytes(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void GetOrCreateSidecar_LiestVorhandenesDokument()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var doc = s.GetOrCreateSidecar(id);
        doc.NumberingStart = 7;
        s.SaveEdited(id, doc, White(10, 10));
        Assert.Equal(7, s.GetOrCreateSidecar(id).NumberingStart);
    }

    [Fact]
    public void GetOrCreateSidecar_UnlesbareJson_WirftUndLaesstDateiUnangetastet()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        var path = Layout.SidecarPath("Standard", id);
        File.WriteAllText(path, "{ kaputt");
        Assert.Throws<UnsupportedFormatException>(() => s.GetOrCreateSidecar(id));
        Assert.Equal("{ kaputt", File.ReadAllText(path));
    }

    [Fact]
    public void SaveEdited_UeberschreibtDasPngUnterGleichemNamen()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var doc = s.GetOrCreateSidecar(id);
        doc.NumberingStart = 5;
        s.SaveEdited(id, doc, Checkerboard(20, 20, 2));
        using var loaded = SKBitmap.Decode(Layout.ImagePath("Standard", id));
        Assert.Equal(20, loaded.Width);
        Assert.Single(s.List());
        Assert.Equal(5, AnnotationJson.Deserialize(File.ReadAllText(Layout.SidecarPath("Standard", id))).NumberingStart);
    }

    [Fact]
    public void SaveEdited_InvalidiertDasVorschaubild()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var doc = s.GetOrCreateSidecar(id);
        var thumb = s.ThumbnailPath(id)!;
        Assert.True(File.Exists(thumb));
        s.SaveEdited(id, doc, White(10, 10));
        Assert.False(File.Exists(thumb));
    }

    [Fact]
    public void SaveEdited_OhneVorhandenesOriginal_SichertDasUnbearbeiteteBildZuerst()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var before = File.ReadAllBytes(Layout.ImagePath("Standard", id));
        s.SaveEdited(id, new AnnotationDocument(), Checkerboard(20, 20, 2));
        Assert.Equal(before, File.ReadAllBytes(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void SaveEdited_MitVorhandenemOriginal_LaesstEsUnveraendert()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        var original = File.ReadAllBytes(Layout.OriginalPath("Standard", id));
        s.SaveEdited(id, new AnnotationDocument(), Checkerboard(20, 20, 2));
        s.SaveEdited(id, new AnnotationDocument(), Checkerboard(30, 30, 2));
        Assert.Equal(original, File.ReadAllBytes(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void GetOrCreateSidecar_HinterlaesstKeineTempDateien()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        var dir = Path.GetDirectoryName(Layout.OriginalPath("Standard", id))!;
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }

    [Fact]
    public void List_GleicheSekunde_SortiertSuffixNumerisch()
    {
        var s = Store();
        var t = At("2026-11-13 14:22:31");
        var ids = Enumerable.Range(0, 11).Select(_ => s.Add(White(5, 5), t)).ToArray();
        Assert.Equal("2026-11-13_14h22_31_11", ids[^1]);
        var listed = s.List().Select(i => i.Id).ToArray();
        Assert.Equal("2026-11-13_14h22_31_11", listed[0]);
        Assert.Equal("2026-11-13_14h22_31_10", listed[1]);
        Assert.Equal("2026-11-13_14h22_31_9", listed[2]);
        Assert.Equal("2026-11-13_14h22_31", listed[^1]);
    }

    [Theory]
    [InlineData(".versteckt")]
    [InlineData(".")]
    public void Rename_PunktAmAnfang_WirftArgumentException(string newId)
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        Assert.Throws<ArgumentException>(() => s.Rename(id, newId));
    }

    [Theory]
    [InlineData("..")]
    [InlineData(@"..\x")]
    [InlineData("a/b")]
    [InlineData(".hidden")]
    [InlineData("")]
    public void Rename_UngueltigeQuelle_WirftArgumentException(string source)
    {
        Assert.Throws<ArgumentException>(() => Store().Rename(source, "Neu"));
    }

    [Fact]
    public void ThumbnailPath_NichtDekodierbaresBild_LiefertNull()
    {
        var s = Store();
        Layout.EnsureWorkspace("Standard");
        File.WriteAllText(Layout.ImagePath("Standard", "kaputt"), "kein png");
        Assert.Null(s.ThumbnailPath("kaputt"));
        Assert.Null(s.ThumbnailPath("gibt-es-nicht"));
    }

    [Fact]
    public void Thumbnail_IstJpegUndTransparenzWirdWeiss()
    {
        var s = Store();
        using var transparent = new SKBitmap(new SKImageInfo(20, 20, SKColorType.Rgba8888, SKAlphaType.Premul));
        transparent.Erase(SKColors.Transparent);
        var id = s.Add(transparent, At("2026-11-13 14:22:31"));
        var thumb = s.ThumbnailPath(id)!;
        var bytes = File.ReadAllBytes(thumb);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xD8, bytes[1]);
        using var decoded = SKBitmap.Decode(thumb);
        var px = decoded.GetPixel(10, 10);
        Assert.True(px.Red >= 250 && px.Green >= 250 && px.Blue >= 250, $"Pixel war {px}");
    }

    [Fact]
    public void List_UeberspringtJsonOhnePng()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        File.Delete(Layout.ImagePath("Standard", id));
        Assert.Empty(s.List());
    }

    [Fact]
    public void List_SortiertNeuesteZuerst()
    {
        var s = Store();
        s.Add(White(5, 5), At("2026-11-13 10:00:00"));
        s.Add(White(5, 5), At("2026-11-13 12:00:00"));
        s.Add(White(5, 5), At("2026-11-12 23:00:00"));
        var list = s.List();
        Assert.Equal(new[] { "2026-11-13_12h00_00", "2026-11-13_10h00_00", "2026-11-12_23h00_00" },
            list.Select(i => i.Id).ToArray());
        Assert.Equal(At("2026-11-13 12:00:00"), list[0].TakenAt);
    }

    [Fact]
    public void List_NichtParsierbarerName_FaelltAufErstellzeitZurueck()
    {
        var s = Store();
        Layout.EnsureWorkspace("Standard");
        File.WriteAllBytes(Layout.ImagePath("Standard", "mein bild"), Png(White(5, 5)));
        var item = Assert.Single(s.List());
        Assert.Equal("mein bild", item.Id);
        Assert.True(Math.Abs((item.TakenAt - DateTimeOffset.Now).TotalMinutes) < 5);
    }

    [Fact]
    public void List_GesperrteDatei_WirftNicht()
    {
        var s = Store();
        var id = s.Add(White(5, 5), At("2026-11-13 10:00:00"));
        using var locked = new FileStream(Layout.ImagePath("Standard", id), FileMode.Open, FileAccess.Read, FileShare.None);
        var ex = Record.Exception(() => s.List());
        Assert.Null(ex);
    }

    [Fact]
    public void Rename_NimmtBildOriginalUndJsonMit_UndVerwirftDieVorschau()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        s.ThumbnailPath(id);
        s.Rename(id, "Fehlerbild");
        Assert.True(File.Exists(Layout.ImagePath("Standard", "Fehlerbild")));
        Assert.True(File.Exists(Layout.SidecarPath("Standard", "Fehlerbild")));
        Assert.True(File.Exists(Layout.OriginalPath("Standard", "Fehlerbild")));
        Assert.False(File.Exists(Layout.ImagePath("Standard", id)));
        Assert.False(File.Exists(Layout.SidecarPath("Standard", id)));
        Assert.False(File.Exists(Layout.OriginalPath("Standard", id)));
        Assert.False(File.Exists(Layout.ThumbPath("Standard", id))); // a cache: dropped, regenerated on demand
        Assert.NotNull(s.ThumbnailPath("Fehlerbild"));
    }

    [Theory]
    [InlineData("image")]
    [InlineData("sidecar")]
    [InlineData("original")]
    public void Rename_GesperrteDatei_RolltAllesZurueck(string locked)
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        var path = locked switch
        {
            "image" => Layout.ImagePath("Standard", id),
            "sidecar" => Layout.SidecarPath("Standard", id),
            _ => Layout.OriginalPath("Standard", id),
        };

        using (Block(path))
            // a lock is an IOException; a read-only folder is refused as UnauthorizedAccessException
        {
            var refused = Record.Exception(() => s.Rename(id, "Neu"));
            if (OperatingSystem.IsWindows()) Assert.IsAssignableFrom<IOException>(refused);
            else Assert.IsType<UnauthorizedAccessException>(refused);
        }

        Assert.True(File.Exists(Layout.ImagePath("Standard", id)));
        Assert.True(File.Exists(Layout.SidecarPath("Standard", id)));
        Assert.True(File.Exists(Layout.OriginalPath("Standard", id)));
        Assert.False(File.Exists(Layout.ImagePath("Standard", "Neu")));
        Assert.False(File.Exists(Layout.SidecarPath("Standard", "Neu")));
        Assert.False(File.Exists(Layout.OriginalPath("Standard", "Neu")));
        Assert.Equal(id, Assert.Single(s.List()).Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a/b")]
    [InlineData(@"a\b")]
    [InlineData("..")]
    [InlineData("a:b")]
    public void Rename_UngueltigerName_WirftArgumentException(string newId)
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        Assert.Throws<ArgumentException>(() => s.Rename(id, newId));
        Assert.True(File.Exists(Layout.ImagePath("Standard", id)));
    }

    [Fact]
    public void Rename_ZielExistiert_WirftArgumentException()
    {
        var s = Store();
        var a = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var b = s.Add(White(10, 10), At("2026-11-13 14:22:32"));
        Assert.Throws<ArgumentException>(() => s.Rename(a, b));
    }

    [Fact]
    public void Delete_EntferntAlleVierDateien()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        s.ThumbnailPath(id);
        s.Delete(id);
        Assert.False(File.Exists(Layout.ImagePath("Standard", id)));
        Assert.False(File.Exists(Layout.SidecarPath("Standard", id)));
        Assert.False(File.Exists(Layout.OriginalPath("Standard", id)));
        Assert.False(File.Exists(Layout.ThumbPath("Standard", id)));
    }

    /// <summary>
    /// Makes changing <paramref name="path"/> fail until disposed. Windows: an exclusive lock. Elsewhere locks are only
    /// advisory, so the folder holding the file becomes read-only (tests must not run as root).
    /// </summary>
    private static IDisposable Block(string path)
    {
        if (OperatingSystem.IsWindows()) return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        return new ReadOnlyDirectory(Path.GetDirectoryName(path)!);
    }

    private sealed class ReadOnlyDirectory : IDisposable
    {
        private readonly string directory;
        private readonly UnixFileMode before;

        public ReadOnlyDirectory(string directory)
        {
            if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            this.directory = directory;
            before = File.GetUnixFileMode(directory);
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        public void Dispose()
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory, before);
        }
    }

    private sealed class FailingRemover(string failing) : IFileRemover
    {
        public void Remove(string path)
        {
            if (path == failing) throw new IOException("simulated: " + path);
            File.Delete(path);
        }
    }

    private sealed class RecordingRemover : IFileRemover
    {
        public List<string> Removed { get; } = [];

        public void Remove(string path)
        {
            Removed.Add(path);
            File.Delete(path);
        }
    }

    [Fact]
    public void Delete_GibtNebendateienZuerstUndDasBildZuletztAnDenEntferner_VorschauEndgueltig()
    {
        var remover = new RecordingRemover();
        var s = new WorkspaceStore(Layout, "Standard", remover);
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);
        s.ThumbnailPath(id);

        s.Delete(id);

        Assert.Equal([Layout.OriginalPath("Standard", id), Layout.SidecarPath("Standard", id), Layout.ImagePath("Standard", id)], remover.Removed);
        Assert.False(File.Exists(Layout.ThumbPath("Standard", id)));
    }

    [Fact]
    public void Delete_UnbearbeiteteAufnahme_GibtNurDasBildAnDenEntferner()
    {
        var remover = new RecordingRemover();
        var s = new WorkspaceStore(Layout, "Standard", remover);
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));

        s.Delete(id);

        Assert.Equal([Layout.ImagePath("Standard", id)], remover.Removed);
    }

    [Fact]
    public void Delete_GesperrteNebendatei_LaesstDasBildStehen()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.GetOrCreateSidecar(id);

        // Windows: the sidecar is locked. Elsewhere an open file can still be deleted, so the remover fails for it instead.
        if (!OperatingSystem.IsWindows())
            s = new WorkspaceStore(Layout, "Standard", new FailingRemover(Layout.SidecarPath("Standard", id)));
        using (OperatingSystem.IsWindows() ? Block(Layout.SidecarPath("Standard", id)) : null)
            Assert.ThrowsAny<IOException>(() => s.Delete(id));

        // the capture is still listed (never an orphaned sidecar without its picture) ...
        Assert.Equal(id, Assert.Single(s.List()).Id);
        Assert.True(File.Exists(Layout.SidecarPath("Standard", id)));
        // ... and the original went first, so what is left opens read-only instead of offering the unannotated original
        Assert.False(File.Exists(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void SaveEdited_GesperrtesBild_DasJsonIstSchonGeschrieben()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        var doc = s.GetOrCreateSidecar(id);
        doc.NumberingStart = 9;

        using (Block(Layout.ImagePath("Standard", id)))
            Assert.ThrowsAny<Exception>(() => s.SaveEdited(id, doc, Checkerboard(20, 20, 2))); // sharing violation: IOException or UnauthorizedAccessException

        Assert.Equal(9, s.GetOrCreateSidecar(id).NumberingStart);
        Assert.True(File.Exists(Layout.OriginalPath("Standard", id)));
    }

    [Fact]
    public void Thumbnail_BildIstVonEinemSchreiberGeoeffnet_WirdTrotzdemErzeugt()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        using var writer = new FileStream(Layout.ImagePath("Standard", id), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        Assert.NotNull(s.ThumbnailPath(id));
    }

    [Fact]
    public void Delete_FehlendeNebendateien_SindKeinFehler()
    {
        var s = Store();
        var id = s.Add(White(10, 10), At("2026-11-13 14:22:31"));
        s.Delete(id);
        s.Delete(id);
        Assert.Empty(s.List());
    }

    [Fact]
    public void Thumbnail_WirdBeiBedarfErzeugtUndBeiAenderungErneuert()
    {
        var s = Store();
        var id = s.Add(White(960, 480), At("2026-11-13 14:22:31"));
        var thumb = s.ThumbnailPath(id)!;
        Assert.Equal(Layout.ThumbPath("Standard", id), thumb);
        using (var bmp = SKBitmap.Decode(thumb))
        {
            Assert.Equal(480, bmp.Width);
            Assert.Equal(240, bmp.Height);
        }

        File.SetLastWriteTimeUtc(thumb, DateTime.UtcNow.AddHours(-2));
        File.WriteAllBytes(Layout.ImagePath("Standard", id), Png(White(100, 400)));
        File.SetLastWriteTimeUtc(Layout.ImagePath("Standard", id), DateTime.UtcNow.AddHours(-1));
        s.ThumbnailPath(id);
        using var regenerated = SKBitmap.Decode(thumb);
        Assert.Equal(100, regenerated.Width);
        Assert.Equal(400, regenerated.Height);
    }

    [Fact]
    public void Thumbnail_WirdNichtHochskaliertUndBleibtOhneAenderungUnveraendert()
    {
        var s = Store();
        var id = s.Add(White(100, 50), At("2026-11-13 14:22:31"));
        var thumb = s.ThumbnailPath(id)!;
        using (var bmp = SKBitmap.Decode(thumb))
        {
            Assert.Equal(100, bmp.Width);
            Assert.Equal(50, bmp.Height);
        }

        var marker = DateTime.UtcNow.AddHours(1);
        File.SetLastWriteTimeUtc(thumb, marker);
        s.ThumbnailPath(id);
        Assert.Equal(marker, File.GetLastWriteTimeUtc(thumb));
    }
}

public sealed class WorkspaceRegistryTests : IDisposable
{
    private readonly string _root = TempDirectory.NewPath("spruce-reg");

    public WorkspaceRegistryTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        TempDirectory.Delete(_root);
    }

    [Fact]
    public void List_LegtStandardAnUndSortiert()
    {
        var l = new PathLayout(_root);
        WorkspaceRegistry.Create(l, "Zeta");
        WorkspaceRegistry.Create(l, "Alpha");
        Assert.Equal(new[] { "Alpha", "Standard", "Zeta" }, WorkspaceRegistry.List(l));
        Assert.True(Directory.Exists(Path.Combine(l.WorkspaceDir("Alpha"), ".spruce")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a/b")]
    [InlineData(@"a\b")]
    [InlineData("..")]
    [InlineData("a..b")]
    [InlineData("a:b")]
    [InlineData("a?b")]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("COM1")]
    public void Create_UngueltigerName_WirftArgumentException(string name)
    {
        Assert.Throws<ArgumentException>(() => WorkspaceRegistry.Create(new PathLayout(_root), name));
    }
}
