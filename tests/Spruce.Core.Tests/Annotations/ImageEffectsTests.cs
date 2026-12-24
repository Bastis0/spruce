using Spruce.Core.Annotations;

namespace Spruce.Core.Tests.Annotations;

public class ImageEffectsModelTests
{
    [Fact]
    public void NeueEffekte_SindDieVorgabe() => Assert.True(new ImageEffects().IsDefault);

    [Fact]
    public void JedeAenderung_MachtDieEffekteZurNichtVorgabe()
    {
        Assert.False(new ImageEffects { Border = BorderStyle.Simple }.IsDefault);
        Assert.False(new ImageEffects { Margin = 4 }.IsDefault);
        Assert.False(new ImageEffects { RotateDegrees = 90 }.IsDefault);
        Assert.False(new ImageEffects { ResizeWidth = 300 }.IsDefault);
        Assert.False(new ImageEffects { Watermark = new WatermarkSettings { Text = "x" } }.IsDefault);
    }

    [Fact]
    public void Reset_SetztAllesAufDieVorgabeZurueck_AufDemselbenObjekt()
    {
        var effects = new ImageEffects
        {
            Border = BorderStyle.Shadowed, BorderColor = "#112233", BorderWidth = 7, Shadow = true, CornerRadius = 12, TornEdges = true,
            Reflection = true, Margin = 16, MarginColor = "#000000", RotateDegrees = 270, FlipHorizontal = true, FlipVertical = true,
            ResizeWidth = 400, Watermark = new WatermarkSettings { Text = "Entwurf" },
        };
        var same = effects;

        effects.Reset();

        Assert.Same(same, effects);
        Assert.True(effects.IsDefault);
        Assert.Null(effects.Watermark);
        Assert.Null(effects.ResizeWidth);
    }
}
