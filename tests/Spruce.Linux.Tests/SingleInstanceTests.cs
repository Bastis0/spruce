namespace Spruce.Linux.Tests;

public sealed class SingleInstanceTests : IDisposable
{
    private readonly string run = Directory.CreateTempSubdirectory("spruce-run-").FullName;
    private const string Program = "/home/x/Werkzeuge für Bilder";

    public void Dispose() => Directory.Delete(run, recursive: true);

    private static Task<string> Receiver(out Action<string> onMessage)
    {
        var received = new TaskCompletionSource<string>();
        onMessage = received.SetResult;
        return received.Task;
    }

    [Fact]
    public async Task ZweiterStart_BenachrichtigtDenErsten()
    {
        var message = Receiver(out var onMessage);
        using var first = SingleInstance.TryAcquire(run, Program, onMessage);
        Assert.NotNull(first);

        Assert.Null(SingleInstance.TryAcquire(run, Program, _ => { }));

        Assert.Equal("capture", await message.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void NachDemEnde_IstDerPlatzWiederFrei()
    {
        SingleInstance.TryAcquire(run, Program, _ => { })!.Dispose();

        using var next = SingleInstance.TryAcquire(run, Program, _ => { });

        Assert.NotNull(next);
    }

    [Fact]
    public async Task VerwaisteSocketDatei_WirdUebernommen()
    {
        // what a killed process leaves behind
        File.WriteAllText(SingleInstance.SocketPath(run, Program), "");
        var message = Receiver(out var onMessage);

        using var first = SingleInstance.TryAcquire(run, Program, onMessage);
        Assert.NotNull(first);
        Assert.Null(SingleInstance.TryAcquire(run, Program, _ => { }));

        Assert.Equal("capture", await message.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void AndererProgrammordner_IstUnabhaengig()
    {
        using var first = SingleInstance.TryAcquire(run, Program, _ => { });
        using var other = SingleInstance.TryAcquire(run, Program + "2", _ => { });

        Assert.NotNull(first);
        Assert.NotNull(other);
    }
}
