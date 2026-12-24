using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

public class ImageEffectsTests
{
    static SKBitmap Apply(SKBitmap src, ImageEffects fx) => ImageEffectsRenderer.Apply(src, fx);

    [Fact]
    public void Rand16_VergrößertDasBildUmZweimal16()
    {
        using var result = Apply(White(40, 30), new ImageEffects { Margin = 16, MarginColor = "#FF0000" });
        Assert.Equal(72, result.Width);
        Assert.Equal(62, result.Height);
        Assert.Equal(new SKColor(255, 0, 0), result.GetPixel(2, 2));
        Assert.Equal(SKColors.White, result.GetPixel(36, 31));
    }

    [Fact]
    public void Rand_OhneFarbe_WirdWeiß()
    {
        using var result = Apply(Checkerboard(10, 10, 5), new ImageEffects { Margin = 4, MarginColor = "" });
        Assert.Equal(SKColors.White, result.GetPixel(1, 1));
    }

    [Fact]
    public void AbgerundeteEcken_MachenDieEckePixelTransparent()
    {
        using var result = Apply(White(60, 60), new ImageEffects { CornerRadius = 20 });
        Assert.Equal(60, result.Width);
        Assert.Equal(0, result.GetPixel(0, 0).Alpha);
        Assert.Equal(0, result.GetPixel(59, 59).Alpha);
        Assert.Equal(255, result.GetPixel(30, 30).Alpha);
    }

    [Fact]
    public void Schlagschatten_VergrößertDasBildUndLässtDieEckeTransparent()
    {
        using var result = Apply(White(60, 60), new ImageEffects { Shadow = true });
        Assert.True(result.Width > 60 && result.Height > 60);
        Assert.Equal(0, result.GetPixel(0, 0).Alpha);
        Assert.Equal(255, result.GetPixel(result.Width / 2, result.Height / 2).Alpha);
    }

    [Fact]
    public void Wasserzeichen_ZeichnetTextAnDerGewähltenEcke()
    {
        var fx = new ImageEffects
        {
            Watermark = new WatermarkSettings { Text = "SPRUCE", Color = "#000000", Opacity = 1, FontSize = 20, Position = WatermarkPosition.BottomRight }
        };
        using var result = Apply(White(200, 100), fx);
        int Dark(SKRectI r)
        {
            var n = 0;
            for (var y = r.Top; y < r.Bottom; y++)
                for (var x = r.Left; x < r.Right; x++)
                    if (result.GetPixel(x, y).Red < 128) n++;
            return n;
        }
        Assert.True(Dark(new SKRectI(100, 50, 200, 100)) > 20);
        Assert.Equal(0, Dark(new SKRectI(0, 0, 100, 50)));
    }

    [Fact]
    public void Drehen90_VertauschtBreiteUndHöhe()
    {
        using var result = Apply(White(40, 20), new ImageEffects { RotateDegrees = 90 });
        Assert.Equal(20, result.Width);
        Assert.Equal(40, result.Height);
    }

    [Fact]
    public void Drehen90_BewegtObenLinksNachObenRechts()
    {
        using var src = White(40, 20);
        src.SetPixel(0, 0, new SKColor(255, 0, 0));
        using var result = Apply(src, new ImageEffects { RotateDegrees = 90 });
        Assert.Equal(new SKColor(255, 0, 0), result.GetPixel(19, 0));
    }

    [Fact]
    public void WaagerechtSpiegeln_VertauschtLinkeUndRechteSpalte()
    {
        using var src = White(10, 10);
        for (var y = 0; y < 10; y++) src.SetPixel(0, y, SKColors.Black);
        using var result = Apply(src, new ImageEffects { FlipHorizontal = true });
        Assert.Equal(SKColors.Black, result.GetPixel(9, 5));
        Assert.Equal(SKColors.White, result.GetPixel(0, 5));
    }

    [Fact]
    public void SenkrechtSpiegeln_VertauschtObenUndUnten()
    {
        using var src = White(10, 10);
        for (var x = 0; x < 10; x++) src.SetPixel(x, 0, SKColors.Black);
        using var result = Apply(src, new ImageEffects { FlipVertical = true });
        Assert.Equal(SKColors.Black, result.GetPixel(5, 9));
    }

    [Fact]
    public void ResizeWidth_BehältDasSeitenverhältnis()
    {
        using var result = Apply(White(200, 100), new ImageEffects { ResizeWidth = 50 });
        Assert.Equal(50, result.Width);
        Assert.Equal(25, result.Height);
    }

    [Fact]
    public void OhneEffekte_GibtDasBildUnverändertZurück()
    {
        using var src = Checkerboard(12, 8, 2);
        using var result = Apply(src, new ImageEffects());
        Assert.NotSame(src, result);
        Assert.Equal(src.Width, result.Width);
        Assert.Equal(src.Height, result.Height);
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 12; x++)
                Assert.Equal(src.GetPixel(x, y), result.GetPixel(x, y));
    }

    [Fact]
    public void ZerschlisseneEcken_SindDeterministischUndLassenEckeTransparent()
    {
        var fx = new ImageEffects { TornEdges = true };
        using var a = Apply(White(80, 80), fx);
        using var b = Apply(White(80, 80), fx);
        Assert.Equal(a.Bytes, b.Bytes);
        Assert.Equal(80, a.Width);
        Assert.Equal(0, a.GetPixel(0, 0).Alpha);
        Assert.Equal(255, a.GetPixel(40, 40).Alpha);
    }

    [Fact]
    public void Spiegelung_VerlängertDasBildNachUnten()
    {
        using var result = Apply(White(60, 60), new ImageEffects { Reflection = true });
        Assert.Equal(60, result.Width);
        Assert.True(result.Height > 60);
        Assert.True(result.GetPixel(30, 61).Alpha > 0);
        Assert.True(result.GetPixel(30, result.Height - 1).Alpha < 10); // fades out
    }

    [Fact]
    public void RahmenSimple_ZeichntRahmenInRahmenfarbe()
    {
        using var result = Apply(White(20, 20), new ImageEffects { Border = BorderStyle.Simple, BorderColor = "#0000FF", BorderWidth = 3 });
        Assert.Equal(26, result.Width);
        Assert.Equal(new SKColor(0, 0, 255), result.GetPixel(1, 13));
        Assert.Equal(SKColors.White, result.GetPixel(13, 13));
    }

    [Fact]
    public void RahmenShadowed_VergrößertDasBildMitSchatten()
    {
        using var result = Apply(White(20, 20), new ImageEffects { Border = BorderStyle.Shadowed, BorderWidth = 2 });
        Assert.True(result.Width > 24);
    }

    [Fact]
    public void RahmenTorn_VergrößertDasBildUndLässtDieEckeTransparent()
    {
        using var result = Apply(White(60, 60), new ImageEffects { Border = BorderStyle.Torn });
        Assert.True(result.Width > 60 && result.Height > 60);
        Assert.Equal(0, result.GetPixel(0, 0).Alpha);
    }

    [Fact]
    public void Rahmen_OhneFarbe_StürztNichtAbUndNutztStandardfarbe()
    {
        using var result = Apply(White(20, 20), new ImageEffects { Border = BorderStyle.Simple, BorderColor = "", BorderWidth = 2 });
        Assert.Equal(new SKColor(0xD8, 0xDC, 0xD9), result.GetPixel(0, 10));
    }

    [Fact]
    public void Rahmen_MitSehGroßemRadius_StürztNichtAb()
    {
        using var result = Apply(White(20, 20), new ImageEffects { Border = BorderStyle.Simple, BorderWidth = 2, CornerRadius = 500 });
        Assert.Equal(24, result.Width);
    }
}
