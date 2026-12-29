using Spruce.Core.Rendering;

namespace Spruce.Linux.Tests;

public sealed class FontSetupTests
{
    [Fact]
    public void FehltSegoeUi_ZeichnetSelawik()
    {
        if (OperatingSystem.IsWindows()) return;
        FontSetup.Install();

        using var system = SkiaSharp.SKTypeface.FromFamilyName("Segoe UI");
        var expected = system?.FamilyName == "Segoe UI" ? "Segoe UI" : "Selawik";

        Assert.Equal(expected, TextFonts.Resolve("Segoe UI").FamilyName);
        Assert.Equal(expected, TextFonts.Resolve("segoe ui").FamilyName);
    }

    [Theory]
    [InlineData("Arial")]
    [InlineData("Calibri")]
    [InlineData("Consolas")]
    [InlineData("Gibt Es Nicht")]
    public void JedeSchriftDesEditors_HatEinenErsatz_DenAuchDieOberflaecheNennt(string family)
    {
        if (OperatingSystem.IsWindows()) return;
        FontSetup.Install();

        var drawn = TextFonts.Resolve(family).FamilyName;

        Assert.False(string.IsNullOrEmpty(drawn));
        if (family != "Gibt Es Nicht") // the text box of the editor must use the face the picture is drawn with
            Assert.EndsWith(drawn, FontSetup.UiFamily(family));
    }
}
