using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

/// <summary>Findings of the review of phases 1 and 2: nothing secondary may stop capturing or the program.</summary>
public sealed class RobustnessTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-robust-").FullName;

    public void Dispose()
    {
        foreach (var directory in Directory.GetDirectories(temp, "*", SearchOption.AllDirectories))
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(temp, recursive: true);
    }

    private sealed class DeadTerminal : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void WriteLine(string? value) => throw new IOException("Input/output error");
    }

    [Fact]
    public void Protokoll_OhneTerminal_SchreibtTrotzdemInDieDatei()
    {
        var file = Path.Combine(temp, "spruce.log");
        var previous = Console.Error;
        Console.SetError(new DeadTerminal());
        try
        {
            AppLog.Open(file);
            AppLog.Write("noch da");
        }
        finally
        {
            Console.SetError(previous);
        }

        Assert.Contains("noch da", File.ReadAllText(file));
    }

    [Fact]
    public void NichtSchreibbareStartdatei_WirdProtokolliert_StattDenStartAbzubrechen()
    {
        if (OperatingSystem.IsWindows()) return;
        var apps = Path.Combine(temp, "applications");
        DesktopEntry.Install(apps, "/alt/Spruce.AppImage");
        File.SetUnixFileMode(Path.Combine(apps, "de.mertinkat.spruce.desktop"), UnixFileMode.UserRead);

        Assert.False(DesktopEntry.RepairIfStale(apps, "/neu/Spruce.AppImage"));
    }

    [Theory]
    [InlineData(false, true, "")] // this attempt wrote the file: take everything back
    [InlineData(true, false, "capture,fullscreen")] // a working set-up existed: bind what it had, nothing new
    public async Task AbgelehntesEinrichten_NimmtNurZurueck_WasEsSelbstAngelegtHat(bool existed, bool removed, string rebound)
    {
        var bound = new List<string>();
        var removals = 0;
        string[] previous = existed ? ["capture", "fullscreen"] : [];

        var trigger = await GlobalHotkeys.SetUpAsync(existed, previous, () => { },
            ids => { bound.Add(string.Join(",", ids)); return Task.FromResult<string?>(null); },
            () => { removals++; return Task.CompletedTask; },
            () => Task.CompletedTask);

        Assert.Null(trigger);
        Assert.Equal(removed ? 1 : 0, removals);
        Assert.Equal(existed ? rebound : null, bound.Skip(1).SingleOrDefault());
    }

    // The desktop shows its key window by itself only for shortcuts it has not seen; afterwards we have to ask for it.
    [Theory]
    [InlineData(false, "", true, "gebunden", null)]                  // new: the desktop asks by itself
    [InlineData(true, "capture,fullscreen", true, "gebunden", null)] // new keys among them: it asks as well
    [InlineData(true, "alle", true, "gebunden,fenster", true)]
    [InlineData(true, "alle", false, "gebunden,fenster", false)]     // a desktop without that window
    public async Task SchonEingerichtet_OeffnetDasFensterDesSystems(bool existed, string previous, bool hasWindow, string calls, bool? shown)
    {
        var log = new List<string>();
        var all = new List<string>();
        await GlobalHotkeys.SetUpAsync(false, [], () => { }, ids => { all.AddRange(ids); return Task.FromResult<string?>("Druck"); },
            () => Task.CompletedTask, () => Task.CompletedTask);
        var before = previous == "alle" ? all : previous.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        bool? result = null;

        await GlobalHotkeys.SetUpAsync(existed, before, () => { },
            _ => { log.Add("gebunden"); return Task.FromResult<string?>("Druck"); },
            () => Task.CompletedTask, () => Task.CompletedTask,
            () => { log.Add("fenster"); result = hasWindow; return Task.FromResult(hasWindow); });

        Assert.Equal(calls, string.Join(",", log));
        Assert.Equal(shown, result);
    }

    [Theory]
    [InlineData(null, "capture,fullscreen,lastregion,delayed")] // set up before "edit" existed: no new key unasked
    [InlineData("capture,edit", "capture,edit")]
    public void BeimStart_WirdNurGebunden_WasEingerichtetWurde(string? stored, string expected) =>
        Assert.Equal(expected, string.Join(",", GlobalHotkeys.BoundIds(stored?.Split(',').ToList())));
}
