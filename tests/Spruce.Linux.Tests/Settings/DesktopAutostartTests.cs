using Spruce.Core.Settings;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests.Settings;

public sealed class DesktopAutostartTests : IDisposable
{
    private readonly string dir = TempDirectory.NewPath("spruce-autostart");
    private readonly AutostartService autostart;
    private string File_ => Path.Combine(dir, "spruce.desktop");

    public DesktopAutostartTests() => autostart = new AutostartService(new DesktopAutostart(dir));

    public void Dispose() => TempDirectory.Delete(dir);

    [Fact]
    public void Einschalten_SchreibtEineStartdatei_AusschaltenLoeschtSie()
    {
        Assert.False(autostart.IsEnabled("/opt/a b/Spruce.AppImage"));

        autostart.Enable("/opt/a b/Spruce.AppImage");

        Assert.Contains("\nExec=\"/opt/a b/Spruce.AppImage\"\n", File.ReadAllText(File_));
        Assert.True(autostart.IsEnabled("/opt/a b/Spruce.AppImage"));
        autostart.Disable();
        Assert.False(File.Exists(File_));
        autostart.Disable(); // twice is fine
    }

    [Fact]
    public void NeuerPfad_WirdBerichtigt_AberNieNeuAngelegt()
    {
        Assert.False(autostart.RepairIfStale("/neu/Spruce.AppImage"));
        Assert.False(File.Exists(File_));

        autostart.Enable("/alt/Spruce.AppImage");
        Assert.True(autostart.RepairIfStale("/neu/Spruce.AppImage"));
        Assert.True(autostart.IsEnabled("/neu/Spruce.AppImage"));
        Assert.False(autostart.RepairIfStale("/neu/Spruce.AppImage"));
    }

    /// <summary>The system settings switch an entry off with Hidden=true: then it is off and stays untouched.</summary>
    [Fact]
    public void VomSystemAbgeschaltet_GiltAlsAus_UndBleibtSo()
    {
        autostart.Enable("/alt/Spruce.AppImage");
        File.AppendAllText(File_, "Hidden=true\n");

        Assert.False(autostart.IsEnabled("/alt/Spruce.AppImage"));
        Assert.False(autostart.RepairIfStale("/neu/Spruce.AppImage"));
        autostart.Enable("/neu/Spruce.AppImage");
        Assert.True(autostart.IsEnabled("/neu/Spruce.AppImage"));
    }
}
