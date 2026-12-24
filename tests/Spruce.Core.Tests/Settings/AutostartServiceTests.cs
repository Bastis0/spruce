using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class AutostartServiceTests
{
    private sealed class FakeRunKey : IRunKey
    {
        public Dictionary<string, string> Values { get; } = new();
        public string? Read(string name) => Values.GetValueOrDefault(name);
        public void Write(string name, string value) => Values[name] = value;
        public void Delete(string name) => Values.Remove(name);
    }

    private readonly FakeRunKey _key = new();

    [Fact]
    public void Enable_SchreibtDenExePfadInAnfuehrungszeichen()
    {
        new AutostartService(_key).Enable(@"C:\Tools\Spruce\Spruce.exe");
        Assert.Equal("\"C:\\Tools\\Spruce\\Spruce.exe\"", _key.Read("Spruce"));
    }

    [Fact]
    public void IsEnabled_VergleichtOhneGrossKleinschreibungUndOhneAnfuehrungszeichen()
    {
        var svc = new AutostartService(_key);
        Assert.False(svc.IsEnabled(@"C:\Tools\Spruce\Spruce.exe"));
        _key.Write("Spruce", "\"c:\\tools\\spruce\\SPRUCE.EXE\"");
        Assert.True(svc.IsEnabled(@"C:\Tools\Spruce\Spruce.exe"));
        _key.Write("Spruce", @"C:\Tools\Spruce\Spruce.exe");
        Assert.True(svc.IsEnabled("\"C:\\Tools\\Spruce\\Spruce.exe\""));
        _key.Write("Spruce", "\"D:\\Alt\\Spruce.exe\"");
        Assert.False(svc.IsEnabled(@"C:\Tools\Spruce\Spruce.exe"));
    }

    [Fact]
    public void RepairIfStale_KorrigiertEinenVeraltetenPfad()
    {
        _key.Write("Spruce", "\"D:\\Alt\\Spruce.exe\"");
        Assert.True(new AutostartService(_key).RepairIfStale(@"C:\Neu\Spruce.exe"));
        Assert.Equal("\"C:\\Neu\\Spruce.exe\"", _key.Read("Spruce"));
    }

    [Fact]
    public void RepairIfStale_AktuellerPfad_TutNichtsUndLiefertFalse()
    {
        _key.Write("Spruce", @"c:\neu\spruce.exe");
        Assert.False(new AutostartService(_key).RepairIfStale(@"C:\Neu\Spruce.exe"));
        Assert.Equal(@"c:\neu\spruce.exe", _key.Read("Spruce"));
    }

    [Fact]
    public void RepairIfStale_OhneEintrag_TutNichtsUndLiefertFalse()
    {
        Assert.False(new AutostartService(_key).RepairIfStale(@"C:\Neu\Spruce.exe"));
        Assert.Null(_key.Read("Spruce"));
    }

    [Fact]
    public void Disable_EntferntDenEintrag()
    {
        var svc = new AutostartService(_key);
        svc.Enable(@"C:\Tools\Spruce\Spruce.exe");
        svc.Disable();
        Assert.Null(_key.Read("Spruce"));
        svc.Disable(); // ohne Eintrag kein Fehler
    }
}
