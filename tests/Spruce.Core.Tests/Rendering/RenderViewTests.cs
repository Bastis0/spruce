using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Rendering;
using Rect = Spruce.Core.Geometry.Rect;

namespace Spruce.Core.Tests.Rendering;

/// <summary>A part of the picture at a zoom: what is drawn while dragging on a very large capture.</summary>
public sealed class RenderViewTests
{
    private static SKBitmap Source()
    {
        var bitmap = new SKBitmap(new SKImageInfo(200, 100, SKColorType.Rgba8888, SKAlphaType.Premul));
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                bitmap.SetPixel(x, y, new SKColor((byte)x, (byte)y, 128));
        return bitmap;
    }

    private static AnnotationDocument Document()
    {
        var doc = new AnnotationDocument { Crop = new CropRect(10, 5, 150, 80) };
        doc.Objects.Add(new ObfuscateObject { Id = "o", Bounds = new Rect(20, 10, 40, 30), Strength = 8 });
        doc.Objects.Add(new RectObject { Id = "r", Bounds = new Rect(50, 20, 60, 40), Color = "#FF0000", Width = 4 });
        return doc;
    }

    [Fact]
    public void Ausschnitt_EntsprichtDemGanzenBild_AnDerStelle()
    {
        using var source = Source();
        var renderer = new SkiaAnnotationRenderer();
        using var full = renderer.Render(source, Document());
        using var view = new SKBitmap(new SKImageInfo(70, 50, SKColorType.Rgba8888, SKAlphaType.Premul));

        renderer.RenderView(source, Document(), view, scale: 1, offsetX: 30, offsetY: 12);

        for (var y = 0; y < view.Height; y++)
            for (var x = 0; x < view.Width; x++)
                Assert.Equal(full.GetPixel(x + 30, y + 12), view.GetPixel(x, y));
    }

    [Fact]
    public void Ausschnitt_Verkleinert_ZeichnetAnDerSkaliertenStelle_UndLaesstDasUebrigeLeer()
    {
        using var source = Source();
        var doc = new AnnotationDocument();
        doc.Objects.Add(new RedactObject { Id = "x", Bounds = new Rect(100, 40, 40, 20), Fill = "#000000" });
        using var view = new SKBitmap(new SKImageInfo(120, 60, SKColorType.Rgba8888, SKAlphaType.Premul));

        new SkiaAnnotationRenderer().RenderView(source, doc, view, scale: 0.5f, offsetX: 0, offsetY: 0);

        Assert.Equal(SKColors.Black, view.GetPixel(60, 25));
        Assert.NotEqual(SKColors.Black, view.GetPixel(40, 25));
        Assert.Equal((byte)0, view.GetPixel(110, 55).Alpha); // beyond the 100×50 the picture takes
    }
}
