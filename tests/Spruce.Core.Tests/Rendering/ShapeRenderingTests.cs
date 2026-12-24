using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

public class ShapeRenderingTests
{
    static readonly SKColor Accent = new(0x1F, 0x5C, 0x3A);

    static SKBitmap Render(SKBitmap src, AnnotationDocument doc) => new SkiaAnnotationRenderer().Render(src, doc);

    [Fact]
    public void Rechteck_ZeichnetRahmenInAkzentfarbe()
    {
        var doc = Doc(new RectObject { Bounds = new(10, 10, 80, 40), Color = "#1F5C3A", Width = 4 });
        var o = Render(White(200, 100), doc);
        Assert.Equal(Accent, o.GetPixel(10, 30));
        Assert.Equal(SKColors.White, o.GetPixel(50, 30));
    }

    [Fact]
    public void Rechteck_MitFüllung_FülltDasInnere()
    {
        var doc = Doc(new RectObject { Bounds = new(10, 10, 80, 40), Fill = "#336699", Width = 4 });
        var o = Render(White(200, 100), doc);
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), o.GetPixel(50, 30));
    }

    [Fact]
    public void Pfeil_ZeichnetSpitzeAmZielpunkt()
    {
        var doc = Doc(new ArrowObject { From = new(10, 50), To = new(150, 50), Width = 4 });
        var o = Render(White(200, 100), doc);
        Assert.Equal(Accent, o.GetPixel(145, 50));
        // Spitze ist breiter als der Schaft
        Assert.Equal(Accent, o.GetPixel(136, 54));
        Assert.Equal(SKColors.White, o.GetPixel(160, 50));
    }

    [Fact]
    public void Pfeil_OhneSpitzen_ZeichnetKeineSpitze()
    {
        var doc = Doc(new ArrowObject { From = new(10, 50), To = new(150, 50), Width = 4, EndHead = ArrowHead.None });
        var o = Render(White(200, 100), doc);
        Assert.Equal(Accent, o.GetPixel(145, 50));
        Assert.Equal(SKColors.White, o.GetPixel(140, 55));
    }

    [Fact]
    public void Pfeil_Gekrümmt_WeichtVonDerGeradenAb()
    {
        var doc = Doc(new ArrowObject { From = new(10, 50), To = new(150, 50), Width = 4, Curved = true, EndHead = ArrowHead.None });
        var o = Render(White(200, 100), doc);
        Assert.NotEqual(Accent, o.GetPixel(80, 50));
        var offLine = Enumerable.Range(0, 100).Any(y => y != 50 && o.GetPixel(80, y) == Accent);
        Assert.True(offLine);
    }

    [Fact]
    public void Linie_ZeichnetVerbindung()
    {
        var doc = Doc(new LineObject { From = new(10, 50), To = new(150, 50), Width = 4 });
        var o = Render(White(200, 100), doc);
        Assert.Equal(Accent, o.GetPixel(80, 50));
    }

    [Fact]
    public void Ellipse_ZeichnetKeineEckenPixel()
    {
        var doc = Doc(new EllipseObject { Bounds = new(10, 10, 80, 40), Fill = "#1F5C3A" });
        var o = Render(White(200, 100), doc);
        Assert.Equal(SKColors.White, o.GetPixel(11, 11));
        Assert.Equal(Accent, o.GetPixel(50, 30));
    }

    [Fact]
    public void Polygon_GeschlossenesFreihandObjekt_ZeichnetGeradeKantenUndDieSchlusskante()
    {
        var f = new FreehandObject { Width = 4, Closed = true };
        f.Points.AddRange([new Point(20, 10), new Point(80, 10), new Point(80, 70)]);
        var o = Render(White(200, 100), Doc(f));

        Assert.Equal(Accent, o.GetPixel(50, 10)); // first edge
        Assert.Equal(Accent, o.GetPixel(80, 40)); // second edge
        Assert.Equal(Accent, o.GetPixel(50, 40)); // closing edge (20,10)-(80,70): a straight diagonal
        Assert.Equal(SKColors.White, o.GetPixel(30, 50)); // below the diagonal, outside the triangle
        Assert.Equal(SKColors.White, o.GetPixel(65, 35)); // inside: outline only, no fill
        Assert.Equal(Accent, o.GetPixel(80, 10)); // the corner stays a corner, nothing is rounded off
    }

    [Fact]
    public void Freihand_VerbindetAllePunkte()
    {
        var f = new FreehandObject { Width = 4 };
        f.Points.AddRange([new Point(10, 10), new Point(60, 10), new Point(60, 60)]);
        var o = Render(White(200, 100), Doc(f));
        Assert.Equal(Accent, o.GetPixel(35, 10));
        Assert.Equal(Accent, o.GetPixel(60, 35));
        Assert.Equal(SKColors.White, o.GetPixel(30, 40));
    }

    [Fact]
    public void Deckkraft50_MischtMitDemUntergrund()
    {
        var doc = Doc(new RectObject { Bounds = new(10, 10, 80, 40), Fill = "#000000", Opacity = 0.5 });
        var o = Render(White(200, 100), doc);
        var p = o.GetPixel(50, 30);
        Assert.InRange(p.Red, 126, 129);
        Assert.InRange(p.Green, 126, 129);
        Assert.Equal(255, p.Alpha);
    }

    [Fact]
    public void Rotation_DrehtUmDenMittelpunkt()
    {
        var doc = Doc(new RectObject { Bounds = new(50, 40, 100, 10), Fill = "#1F5C3A", RotationDegrees = 90 });
        var o = Render(White(200, 100), doc);
        Assert.Equal(Accent, o.GetPixel(100, 20));
        Assert.Equal(SKColors.White, o.GetPixel(60, 45));
    }

    [Fact]
    public void Strichart_Gestrichelt_HatLücken()
    {
        var doc = Doc(new LineObject { From = new(0, 50), To = new(200, 50), Width = 4, Dash = DashStyle.Dashed });
        var o = Render(White(200, 100), doc);
        var colors = Enumerable.Range(0, 200).Select(x => o.GetPixel(x, 50)).ToList();
        Assert.Contains(Accent, colors);
        Assert.Contains(SKColors.White, colors);
    }

    [Fact]
    public void Schatten_ZeichnetDunklenSchattenNebenDemObjekt()
    {
        var doc = Doc(new RectObject { Bounds = new(10, 10, 40, 40), Fill = "#1F5C3A", Shadow = true });
        var o = Render(White(200, 100), doc);
        Assert.NotEqual(SKColors.White, o.GetPixel(52, 52));
        Assert.Equal(Accent, o.GetPixel(30, 30));
    }

    [Fact]
    public void Zuschnitt_LiefertNurDenAusschnitt()
    {
        var doc = Doc();
        doc.Crop = new CropRect(10, 20, 50, 30);
        var o = Render(White(200, 100), doc);
        Assert.Equal(50, o.Width);
        Assert.Equal(30, o.Height);
    }

    [Fact]
    public void Zuschnitt_MitNullGröße_BedeutetKeinZuschnitt()
    {
        var o = Render(White(200, 100), Doc());
        Assert.Equal(200, o.Width);
        Assert.Equal(100, o.Height);
    }

    [Fact]
    public void Objekte_OhneMaler_WerfenStattUebersprungenZuWerden()
    {
        var renderer = new SkiaAnnotationRenderer(Array.Empty<IObjectPainter>());
        Assert.Throws<InvalidOperationException>(() => renderer.Render(White(50, 50), Doc(new StepObject())));
    }

    [Fact]
    public void Render_ÄndertDasQuellbitmapNicht()
    {
        var src = White(200, 100);
        var o = Render(src, Doc(new RectObject { Bounds = new(10, 10, 80, 40), Fill = "#000000" }));
        Assert.NotSame(src, o);
        Assert.Equal(SKColors.White, src.GetPixel(50, 30));
        Assert.Equal(SKColors.Black, o.GetPixel(50, 30));
    }

    [Fact]
    public void Render_ZeichnetAufDemQuellinhalt()
    {
        var o = Render(Checkerboard(40, 40, 10), Doc());
        Assert.Equal(SKColors.Black, o.GetPixel(5, 5));
        Assert.Equal(SKColors.White, o.GetPixel(15, 5));
    }
}
