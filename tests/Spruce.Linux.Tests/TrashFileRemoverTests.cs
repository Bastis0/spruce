using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

/// <summary>Deleting goes to the freedesktop.org trash; when that is impossible the file stays where it is.</summary>
public sealed class TrashFileRemoverTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-trash");
    private readonly string data;

    public TrashFileRemoverTests()
    {
        data = Path.Combine(root, "data");
        Directory.CreateDirectory(root);
    }

    public void Dispose() => TempDirectory.Delete(root);

    private string Put(string relative, string content = "x")
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static string[] Info(string trash, string name) => File.ReadAllLines(Path.Combine(trash, "info", name + ".trashinfo"));

    [Fact]
    public void Datei_LiegtImPapierkorb_MitPfadUndZeit()
    {
        if (OperatingSystem.IsWindows()) return;
        var file = Put("Bilder für mich/a #1.png", "bild");
        var before = DateTime.Now.AddSeconds(-2);

        new TrashFileRemover(data).Remove(file);

        var trash = Path.Combine(data, "Trash");
        Assert.False(File.Exists(file));
        Assert.Equal("bild", File.ReadAllText(Path.Combine(trash, "files", "a #1.png")));
        var info = Info(trash, "a #1.png");
        Assert.Equal("[Trash Info]", info[0]);
        Assert.EndsWith("/Bilder%20f%C3%BCr%20mich/a%20%231.png", info[1]);
        Assert.StartsWith("Path=/", info[1]);
        var when = DateTime.ParseExact(info[2]["DeletionDate=".Length..], "yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(when, before, DateTime.Now.AddSeconds(2));
    }

    [Fact]
    public void GleicherName_Zweimal_ErgibtZweiEintraege()
    {
        if (OperatingSystem.IsWindows()) return;
        var remover = new TrashFileRemover(data);

        remover.Remove(Put("eins/a.png", "1"));
        remover.Remove(Put("zwei/a.png", "2"));

        var trash = Path.Combine(data, "Trash");
        Assert.Equal(["1", "2"], Directory.GetFiles(Path.Combine(trash, "files")).Select(File.ReadAllText).Order());
        Assert.Equal(2, Directory.GetFiles(Path.Combine(trash, "info")).Length);
    }

    [Fact]
    public void AnderesLaufwerk_NimmtDessenPapierkorb_MitRelativemPfad()
    {
        if (OperatingSystem.IsWindows()) return;
        var drive = Path.Combine(root, "stick");
        var file = Put("stick/fotos/a.png");
        var remover = new TrashFileRemover(data, p => p.StartsWith(drive, StringComparison.Ordinal) ? drive : "/", userId: 1234);

        remover.Remove(file);

        var trash = Path.Combine(drive, ".Trash-1234");
        Assert.True(File.Exists(Path.Combine(trash, "files", "a.png")));
        Assert.Equal("Path=fotos/a.png", Info(trash, "a.png")[1]);
        Assert.False(Directory.Exists(Path.Combine(data, "Trash")));
    }

    [Fact]
    public void KeinPapierkorbMoeglich_DateiBleibt_UndEsWirft()
    {
        if (OperatingSystem.IsWindows()) return;
        var file = Put("a.png", "bild");
        Put("data", "steht im Weg"); // a file where the data folder should be

        Assert.ThrowsAny<IOException>(() => new TrashFileRemover(data).Remove(file));

        Assert.Equal("bild", File.ReadAllText(file));
    }

    [Fact]
    public void VerschiebenScheitert_LaesstKeinenEintragZurueck()
    {
        if (OperatingSystem.IsWindows()) return;

        Assert.ThrowsAny<IOException>(() => new TrashFileRemover(data).Remove(Path.Combine(root, "gibt-es-nicht.png")));

        var info = Path.Combine(data, "Trash", "info");
        Assert.True(!Directory.Exists(info) || Directory.GetFiles(info).Length == 0);
    }
}
