using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Storage;

public class ExportTargetGuardTests
{
    private static readonly PathLayout Layout = new(Path.Combine(Path.GetTempPath(), "spruce-guard"));

    private static bool Protected(string target, string workspace = "Standard", string id = "20260101-120000") =>
        ExportTargetGuard.IsProtected(Layout, workspace, id, target);

    [Fact]
    public void EigenePngOriginalSidecarUndVorschaubild_SindGeschuetzt()
    {
        Assert.True(Protected(Layout.ImagePath("Standard", "20260101-120000")));
        Assert.True(Protected(Layout.OriginalPath("Standard", "20260101-120000")));
        Assert.True(Protected(Layout.SidecarPath("Standard", "20260101-120000")));
        Assert.True(Protected(Layout.ThumbPath("Standard", "20260101-120000")));
        Assert.True(Protected(Layout.SettingsFile));
    }

    [Fact]
    public void GrossKleinUndUmwegeInDerPfadangabe_ZaehlenAuch()
    {
        var path = Layout.ImagePath("Standard", "20260101-120000").ToUpperInvariant();
        Assert.True(Protected(path));
        Assert.True(Protected(Path.Combine(Layout.WorkspaceDir("Standard"), "x", "..", "20260101-120000.png")));
    }

    [Theory]
    [InlineData("Standard", ".spruce", "anderes.src.png")]
    [InlineData("Projekt", ".thumbs", "x.jpg")]
    [InlineData("Projekt", ".SPRUCE", "x.json")]
    public void VersteckteOrdnerJedesArbeitsbereichs_SindGeschuetzt(string workspace, string folder, string file) =>
        Assert.True(Protected(Path.Combine(Layout.WorkspaceDir(workspace), folder, file)));

    [Fact]
    public void FremdeAufnahmeImSelbenArbeitsbereich_UndNormaleOrdner_SindFrei()
    {
        Assert.False(Protected(Layout.ImagePath("Standard", "anderes-bild")));
        Assert.False(Protected(Path.Combine(Path.GetTempPath(), "bilder", "export.png")));
        Assert.False(Protected(Path.Combine(Layout.WorkspaceDir("Standard"), "unterordner", "x.png")));
        Assert.False(Protected(Path.Combine(Layout.WorkspaceDir("Standard"), ".spruce"))); // the folder itself is no file target
    }

    [Fact]
    public void LeererPfad_IstGeschuetzt() => Assert.True(Protected(""));
}
