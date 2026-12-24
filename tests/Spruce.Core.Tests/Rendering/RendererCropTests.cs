using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

/// <summary>Objects live in cropped-image space: painted at their stored coordinates onto the cropped canvas.</summary>
public class RendererCropTests
{
    [Fact]
    public void Zuschnitt_ObjekteWerdenInZugeschnittenenKoordinatenGezeichnet()
    {
        var doc = Doc(new RectObject { Bounds = new(5, 5, 20, 20), Fill = "#336699", Width = 0 });
        doc.Crop = new CropRect(10, 20, 100, 60);
        var o = new SkiaAnnotationRenderer().Render(White(200, 100), doc);
        Assert.Equal(100, o.Width);
        Assert.Equal(60, o.Height);
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), o.GetPixel(15, 15));
        Assert.Equal(SKColors.White, o.GetPixel(40, 40));
    }

    [Fact]
    public void Zuschnitt_QuellpixelLandenBeiQuelleMinusZuschnittsursprung()
    {
        var src = White(200, 100);
        for (var y = 50; y < 54; y++)
            for (var x = 60; x < 64; x++)
                src.SetPixel(x, y, new SKColor(255, 0, 0));
        var doc = Doc();
        doc.Crop = new CropRect(10, 20, 100, 60);
        var o = new SkiaAnnotationRenderer().Render(src, doc);
        Assert.Equal(new SKColor(255, 0, 0), o.GetPixel(50, 30));
        Assert.Equal(new SKColor(255, 0, 0), o.GetPixel(53, 33));
        Assert.Equal(SKColors.White, o.GetPixel(49, 29));
        Assert.Equal(SKColors.White, o.GetPixel(54, 34));
    }

    [Theory]
    [InlineData(-5, 10)]
    [InlineData(10, -5)]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    public void Zuschnitt_NichtPositiveGrößeBedeutetKeinZuschnitt(int w, int h)
    {
        var doc = Doc();
        doc.Crop = new CropRect(10, 10, w, h);
        var o = new SkiaAnnotationRenderer().Render(White(200, 100), doc);
        Assert.Equal(200, o.Width);
        Assert.Equal(100, o.Height);
    }

    [Fact]
    public void Freihand_EinzelnerPunktZeichnetRundenPunktMitDurchmesserBreite()
    {
        var f = new FreehandObject { Width = 10 };
        f.Points.Add(new Point(50, 50));
        var o = new SkiaAnnotationRenderer().Render(White(100, 100), Doc(f));
        Assert.Equal(new SKColor(0x1F, 0x5C, 0x3A), o.GetPixel(50, 50));
        Assert.Equal(new SKColor(0x1F, 0x5C, 0x3A), o.GetPixel(53, 50));
        Assert.Equal(SKColors.White, o.GetPixel(57, 50));
        Assert.Equal(SKColors.White, o.GetPixel(55, 55)); // rund, nicht eckig
    }

    [Fact]
    public void Freihand_GestrichelteLinieHatKeineRundenKappen()
    {
        var f = new FreehandObject { Width = 10, Dash = DashStyle.Dashed };
        f.Points.Add(new Point(10, 50));
        f.Points.Add(new Point(100, 50));
        var o = new SkiaAnnotationRenderer().Render(White(120, 100), Doc(f));
        // Erster Strich 10..40, Lücke 40..50. Runde Kappen würden bis 45 in die Lücke ragen.
        Assert.Equal(SKColors.White, o.GetPixel(43, 50));
    }
}
