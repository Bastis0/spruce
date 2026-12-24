using Spruce.Core.Geometry;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _root = TempDirectory.NewPath("spruce-set");

    public SettingsStoreTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        TempDirectory.Delete(_root);
    }

    private PathLayout Layout => new(_root);

    private static Hotkey Key(string text) => Hotkey.Parse(text)!.Value;

    [Fact]
    public void Load_OhneDatei_LiefertVorgabenMitTannengruen()
    {
        var s = new SettingsStore(Layout).Load();
        Assert.Equal("#1F5C3A", s.DefaultAnnotationColor);
        Assert.Equal(Key("PrintScreen"), s.CaptureQuick);
        Assert.Equal(Key("Ctrl+PrintScreen"), s.CaptureEdit);
        Assert.Equal(Key("Alt+PrintScreen"), s.CaptureActiveWindow);
        Assert.Equal(Key("Shift+PrintScreen"), s.CaptureFullScreen);
        Assert.Equal(Key("None"), s.ColorPicker);
        Assert.True(s.CaptureLastRegion.IsNone);
        Assert.True(s.CaptureDelayed.IsNone);
        Assert.True(s.OpenWorkspace.IsNone);
        Assert.Equal("Standard", s.ActiveWorkspace);
        Assert.Equal(4, s.DefaultStrokeWidth);
        Assert.Equal(ThumbnailSize.Medium, s.ThumbnailSize);
        Assert.Equal(160, s.ThumbnailPixels);
        Assert.False(s.Autostart);
        Assert.False(s.CaptureMouseCursor);
        Assert.Equal(3, s.CaptureDelaySeconds);
        Assert.Null(s.LastRegion);
        Assert.Null(s.LastExportFolder);
        Assert.Null(s.WorkspaceWindowBounds);
        Assert.Null(s.EditorWindowBounds);
    }

    [Fact]
    public void RoundTrip_ErhaeltAlleFelder()
    {
        var store = new SettingsStore(Layout);
        var s = new AppSettings
        {
            CaptureQuick = Key("Ctrl+Shift+F9"),
            CaptureEdit = Key("None"),
            CaptureActiveWindow = Key("Alt+Win+A"),
            CaptureFullScreen = Key("Ctrl+Alt+Shift+Win+PageDown"),
            CaptureLastRegion = Key("F12"),
            CaptureDelayed = Key("Ctrl+5"),
            ColorPicker = Key("Shift+Space"),
            OpenWorkspace = Key("Win+Home"),
            ActiveWorkspace = "Projekt Ä",
            DefaultAnnotationColor = "#112233",
            DefaultStrokeWidth = 9,
            ThumbnailSize = ThumbnailSize.ExtraLarge,
            ThumbnailPixels = 240,
            Autostart = true,
            CaptureMouseCursor = true,
            CaptureDelaySeconds = 7,
            LastRegion = new PixelRect(-1920, 10, 640, 480),
            LastExportFolder = @"D:\Bilder\Export Ä",
            WorkspaceWindowBounds = new WorkspaceWindowBounds(-1500.5, 40, 900, 600.25, true),
            EditorWindowBounds = new WorkspaceWindowBounds(30.5, -20, 1280, 800.75, true),
            EditorGridVisible = true,
            EditorGridSnap = true,
            EditorGridSpacing = 35,
            EditorGridOpacityPercent = 65,
        };
        store.Save(s);
        var r = store.Load();

        Assert.Equal(s.CaptureQuick, r.CaptureQuick);
        Assert.Equal(s.CaptureEdit, r.CaptureEdit);
        Assert.Equal(s.CaptureActiveWindow, r.CaptureActiveWindow);
        Assert.Equal(s.CaptureFullScreen, r.CaptureFullScreen);
        Assert.Equal(s.WorkspaceWindowBounds, r.WorkspaceWindowBounds);
        Assert.Equal(s.EditorWindowBounds, r.EditorWindowBounds);
        Assert.Equal(s.CaptureLastRegion, r.CaptureLastRegion);
        Assert.Equal(s.CaptureDelayed, r.CaptureDelayed);
        Assert.Equal(s.ColorPicker, r.ColorPicker);
        Assert.Equal(s.OpenWorkspace, r.OpenWorkspace);
        Assert.Equal("Projekt Ä", r.ActiveWorkspace);
        Assert.Equal("#112233", r.DefaultAnnotationColor);
        Assert.Equal(9, r.DefaultStrokeWidth);
        Assert.Equal(ThumbnailSize.ExtraLarge, r.ThumbnailSize);
        Assert.Equal(240, r.ThumbnailPixels);
        Assert.True(r.Autostart);
        Assert.True(r.CaptureMouseCursor);
        Assert.Equal(7, r.CaptureDelaySeconds);
        Assert.Equal(new PixelRect(-1920, 10, 640, 480), r.LastRegion);
        Assert.Equal(@"D:\Bilder\Export Ä", r.LastExportFolder);
        Assert.True(r.EditorGridVisible);
        Assert.True(r.EditorGridSnap);
        Assert.Equal(35, r.EditorGridSpacing);
        Assert.Equal(65, r.EditorGridOpacityPercent);
    }

    [Fact]
    public void Load_OhneDatei_RasterIstAusMitAbstand20UndSichtbarkeit30()
    {
        var s = new SettingsStore(Layout).Load();

        Assert.False(s.EditorGridVisible);
        Assert.False(s.EditorGridSnap);
        Assert.Equal(20, s.EditorGridSpacing);
        Assert.Equal(30, s.EditorGridOpacityPercent);
    }

    [Theory]
    [InlineData(0, 1, 5, 10)]
    [InlineData(-4, 3, 5, 10)]
    [InlineData(5, 10, 5, 10)]
    [InlineData(100, 100, 100, 100)]
    [InlineData(101, 101, 100, 100)]
    [InlineData(99999, 99999, 100, 100)]
    public void Load_RasterWerteAusHandBearbeiteterDatei_WerdenBegrenzt(int spacing, int opacity, int expectedSpacing, int expectedOpacity)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, $"{{ \"editorGridSpacing\": {spacing}, \"editorGridOpacityPercent\": {opacity}, \"editorGridVisible\": true }}");

        var s = new SettingsStore(Layout).Load();

        Assert.Equal(expectedSpacing, s.EditorGridSpacing);
        Assert.Equal(expectedOpacity, s.EditorGridOpacityPercent);
        Assert.True(s.EditorGridVisible);
    }

    [Fact]
    public void Load_BeiKaputterDatei_LiefertVorgabenStattZuWerfen_UndBehaeltDieDateiAlsBak()
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ das ist kein json");
        var s = new SettingsStore(Layout).Load();
        Assert.Equal("#1F5C3A", s.DefaultAnnotationColor);
        Assert.Equal("{ das ist kein json", File.ReadAllText(Layout.SettingsFile + ".bak"));
    }

    [Fact]
    public void Load_FalscherWerttyp_GiltAlsKaputt()
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"autostart\": \"ja\" }");
        var s = new SettingsStore(Layout).Load();
        Assert.False(s.Autostart);
        Assert.True(File.Exists(Layout.SettingsFile + ".bak"));
    }

    [Fact]
    public void Load_FehlendeUndUnbekannteFelder_NutztVorgabenUndIgnoriertRest()
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"defaultStrokeWidth\": 8, \"zukunft\": { \"x\": 1 } }");
        var s = new SettingsStore(Layout).Load();
        Assert.Equal(8, s.DefaultStrokeWidth);
        Assert.Equal("#1F5C3A", s.DefaultAnnotationColor);
        Assert.Equal(Key("PrintScreen"), s.CaptureQuick);
        Assert.False(File.Exists(Layout.SettingsFile + ".bak"));
    }

    [Fact]
    public void Load_UnlesbarerHotkeyText_WirdZuUnbelegt()
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"captureQuick\": \"Quatsch\", \"autostart\": true }");
        var s = new SettingsStore(Layout).Load();
        Assert.True(s.CaptureQuick.IsNone);
        Assert.True(s.Autostart);
    }

    [Theory]
    [InlineData("\"activeWorkspace\": \"a/b\"")]
    [InlineData("\"activeWorkspace\": \"..\"")]
    [InlineData("\"activeWorkspace\": \"\"")]
    [InlineData("\"activeWorkspace\": \"CON\"")]
    public void Load_UngueltigerArbeitsbereich_WirdStandard(string field)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ " + field + " }");
        Assert.Equal("Standard", new SettingsStore(Layout).Load().ActiveWorkspace);
    }

    [Fact]
    public void Load_GueltigerArbeitsbereich_BleibtErhalten()
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"activeWorkspace\": \"Projekt\" }");
        Assert.Equal("Projekt", new SettingsStore(Layout).Load().ActiveWorkspace);
    }

    [Theory]
    [InlineData(-5, 60)]
    [InlineData(59, 60)]
    [InlineData(300, 300)]
    [InlineData(100000, 600)]
    public void Load_BegrenztThumbnailPixels(int stored, int expected)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"thumbnailPixels\": " + stored + " }");
        Assert.Equal(expected, new SettingsStore(Layout).Load().ThumbnailPixels);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(7, 7)]
    [InlineData(500, 40)]
    public void Load_BegrenztStrichstaerke(int stored, int expected)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"defaultStrokeWidth\": " + stored + " }");
        Assert.Equal(expected, new SettingsStore(Layout).Load().DefaultStrokeWidth);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(10, 10)]
    [InlineData(99, 30)]
    public void Load_BegrenztVerzoegerung(int stored, int expected)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"captureDelaySeconds\": " + stored + " }");
        Assert.Equal(expected, new SettingsStore(Layout).Load().CaptureDelaySeconds);
    }

    [Theory]
    [InlineData("#112233", "#112233")]
    [InlineData("#aabbcc", "#aabbcc")]
    [InlineData("red", "#1F5C3A")]
    [InlineData("#123", "#1F5C3A")]
    [InlineData("#12345G", "#1F5C3A")]
    [InlineData("", "#1F5C3A")]
    [InlineData("#11223344", "#1F5C3A")]
    public void Load_PruefeFarbeAlsRRGGBB(string stored, string expected)
    {
        Directory.CreateDirectory(Layout.DataRoot);
        File.WriteAllText(Layout.SettingsFile, "{ \"defaultAnnotationColor\": \"" + stored + "\" }");
        Assert.Equal(expected, new SettingsStore(Layout).Load().DefaultAnnotationColor);
    }

    [Fact]
    public void Save_SchreibtLesbaresEingerruecktesJson_UndLegtVerzeichnisAn()
    {
        Assert.False(Directory.Exists(Layout.DataRoot));
        new SettingsStore(Layout).Save(new AppSettings());
        var json = File.ReadAllText(Layout.SettingsFile);
        Assert.Contains(Environment.NewLine + "  \"", json);
        Assert.Contains("\"captureQuick\": \"PrintScreen\"", json);
        Assert.Contains("\"captureEdit\": \"Ctrl+PrintScreen\"", json);
        Assert.Contains("\"colorPicker\": \"None\"", json);
        Assert.Contains("\"thumbnailSize\": \"medium\"", json);
        Assert.Contains("\"defaultAnnotationColor\": \"#1F5C3A\"", json);
        Assert.Empty(Directory.GetFiles(Layout.DataRoot, "*.tmp"));
    }
}
