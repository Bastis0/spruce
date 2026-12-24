using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Storage;

public class PathLayoutTests
{
    private const string Id = "2026-11-13_14h22_31";

    private static PathLayout Layout() => new(@"C:\Tools\Spruce");

    [Fact]
    public void DataRoot_LiegtNebenDerExe()
    {
        Assert.Equal(@"C:\Tools\Spruce\SpruceData", Layout().DataRoot);
    }

    [Fact]
    public void SettingsUndWorkspacesRoot_LiegenImDataRoot()
    {
        var l = Layout();
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\settings.json", l.SettingsFile);
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces", l.WorkspacesRoot);
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces\Standard", l.WorkspaceDir("Standard"));
    }

    [Fact]
    public void SidecarUndOriginal_LiegenImPunktOrdner()
    {
        var l = Layout();
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces\Standard\.spruce\2026-11-13_14h22_31.json",
                     l.SidecarPath("Standard", Id));
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces\Standard\.spruce\2026-11-13_14h22_31.src.png",
                     l.OriginalPath("Standard", Id));
    }

    [Fact]
    public void ImagePath_LiegtDirektImArbeitsbereich()
    {
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces\Standard\2026-11-13_14h22_31.png",
                     Layout().ImagePath("Standard", Id));
    }

    [Fact]
    public void ThumbPath_LiegtImThumbsOrdner()
    {
        Assert.Equal(@"C:\Tools\Spruce\SpruceData\Workspaces\Standard\.thumbs\2026-11-13_14h22_31.jpg",
                     Layout().ThumbPath("Standard", Id));
    }

    [Fact]
    public void EnsureWorkspace_LegtVerzeichnisseAnUndVerstecktPunktOrdner()
    {
        var exeDir = TempDirectory.NewPath("spruce-test");
        try
        {
            var l = new PathLayout(exeDir);
            l.EnsureWorkspace("Standard");
            var ws = l.WorkspaceDir("Standard");
            Assert.True(Directory.Exists(ws));
            var spruce = Path.Combine(ws, ".spruce");
            var thumbs = Path.Combine(ws, ".thumbs");
            Assert.True(Directory.Exists(spruce));
            Assert.True(Directory.Exists(thumbs));
            Assert.True(File.GetAttributes(spruce).HasFlag(FileAttributes.Hidden));
            Assert.True(File.GetAttributes(thumbs).HasFlag(FileAttributes.Hidden));
            Assert.False(File.GetAttributes(ws).HasFlag(FileAttributes.Hidden));
            l.EnsureWorkspace("Standard"); // idempotent
        }
        finally
        {
            TempDirectory.Delete(exeDir);
        }
    }
}
