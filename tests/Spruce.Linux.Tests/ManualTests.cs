using System.Text.RegularExpressions;
using Spruce.Linux.Manual;

namespace Spruce.Linux.Tests;

public sealed class ManualTests
{
    private static IReadOnlyList<ManualChapter> Parse(params string[] lines) => ManualDocument.Parse(string.Join("\r\n", lines));

    private static string Text(IEnumerable<ManualRun> runs) => string.Concat(runs.Select(r => r.Text));

    [Fact]
    public void Kapitel_BeginnenBeiZweiRauten_DerVorspannTraegtDenTitel()
    {
        var chapters = Parse("# Handbuch", "", "Vorweg.", "", "## 1. Start", "Text.", "## 2. Ende", "### Unterpunkt");

        Assert.Equal(["Handbuch", "1. Start", "2. Ende"], chapters.Select(c => c.Title));
        Assert.Equal("Vorweg.", Text(Assert.Single(chapters[0].Blocks).Runs));
        var heading = Assert.Single(chapters[2].Blocks);
        Assert.Equal((ManualKind.Heading, "Unterpunkt"), (heading.Kind, Text(heading.Runs)));
    }

    [Fact]
    public void Absatz_UndListen_AuchUeberMehrereZeilen()
    {
        var blocks = Parse("## K", "Eine Zeile", "und noch eine.", "", "- Punkt", "  geht weiter", "- Zweiter", "", "1. Eins", "12. Zwölf")[0].Blocks;

        Assert.Equal(
            [(ManualKind.Paragraph, "Eine Zeile und noch eine.", null), (ManualKind.Bullet, "Punkt geht weiter", null),
             (ManualKind.Bullet, "Zweiter", null), (ManualKind.Number, "Eins", "1."), (ManualKind.Number, "Zwölf", "12.")],
            blocks.Select(b => (b.Kind, Text(b.Runs), b.Marker)));
    }

    [Fact]
    public void Tabelle_OhneTrennzeile_MitAuszeichnungInZellen()
    {
        var block = Assert.Single(Parse("## K", "| Taste | Wirkung |", "|---|---|", "| `F2` | **Um**benennen |")[0].Blocks);

        Assert.Equal(ManualKind.Table, block.Kind);
        Assert.Equal(2, block.Rows!.Count);
        Assert.Equal(["Taste", "Wirkung"], block.Rows[0].Select(Text));
        Assert.Equal([new ManualRun("F2", Code: true)], block.Rows[1][0]);
        Assert.Equal([new ManualRun("Um", Bold: true), new ManualRun("benennen")], block.Rows[1][1]);
    }

    [Fact]
    public void FettUndCode_WerdenLaeufe_UnpaarigesBleibtText()
    {
        var runs = Parse("## K", "a **b** `c_d` e ** f `g")[0].Blocks[0].Runs;

        Assert.Equal([new ManualRun("a "), new ManualRun("b", Bold: true), new ManualRun(" "), new ManualRun("c_d", Code: true),
            new ManualRun(" e ** f `g")], runs);
    }

    [Fact]
    public void DasEingebauteHandbuch_EnthaeltNurDarstellbares()
    {
        var text = ManualDocument.BuiltInText();
        var chapters = ManualDocument.Parse(text);

        Assert.True(chapters.Count >= 10);
        Assert.DoesNotContain("](", text);
        Assert.DoesNotContain("```", text);
        Assert.DoesNotMatch(new Regex("<[a-zA-Z/!]"), text);
        var runs = chapters.SelectMany(c => c.Blocks).SelectMany(b => b.Runs.Concat(b.Rows?.SelectMany(r => r.SelectMany(cell => cell)) ?? []));
        // a marker left in the text means it was not understood
        Assert.DoesNotContain(runs, r => !r.Code && (r.Text.Contains("**") || r.Text.Contains('`') || r.Text.StartsWith('#')));
    }
}
