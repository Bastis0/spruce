using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class DesktopEntryTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-desktop-").FullName;

    public void Dispose() => Directory.Delete(temp, recursive: true);

    private string Apps => Path.Combine(temp, "applications");
    private string Entry => Path.Combine(Apps, "de.mertinkat.spruce.desktop");

    [Fact]
    public void Einrichten_SchreibtDenPfadInAnfuehrungszeichen()
    {
        DesktopEntry.Install(Apps, "/home/x/Meine Programme/100% $echt/Spruce.AppImage");

        var lines = File.ReadAllLines(Entry);
        // desktop entry rules: quoted, $ escaped (and the backslash doubled for the string level), % doubled
        Assert.Contains("""Exec="/home/x/Meine Programme/100%% \\$echt/Spruce.AppImage" """.TrimEnd(), lines);
        Assert.Contains("Name=Spruce", lines);
        Assert.Contains("NoDisplay=true", lines);
        Assert.True(DesktopEntry.Exists(Apps));
    }

    [Fact]
    public void Verschoben_WirdBerichtigt_AberNieNeuAngelegt()
    {
        Assert.False(DesktopEntry.RepairIfStale(Apps, "/neu/Spruce.AppImage"));
        Assert.False(File.Exists(Entry));

        DesktopEntry.Install(Apps, "/alt/Spruce.AppImage");
        Assert.True(DesktopEntry.RepairIfStale(Apps, "/neu/Spruce.AppImage"));
        Assert.Contains("Exec=\"/neu/Spruce.AppImage\"", File.ReadAllLines(Entry));
        Assert.False(DesktopEntry.RepairIfStale(Apps, "/neu/Spruce.AppImage"));
    }

    [Fact]
    public void ZweimalEntfernen_IstHarmlos()
    {
        DesktopEntry.Remove(Apps);
        DesktopEntry.Install(Apps, "/a/Spruce.AppImage");

        DesktopEntry.Remove(Apps);
        DesktopEntry.Remove(Apps);

        Assert.False(DesktopEntry.Exists(Apps));
    }
}
