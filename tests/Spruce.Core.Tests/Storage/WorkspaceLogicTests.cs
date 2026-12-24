using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Storage;

public class DeleteConfirmationTests
{
    [Fact]
    public void OhneAsk_LöschtConfirmNichts()
    {
        var c = new DeleteConfirmation();
        Assert.False(c.IsPending);
        Assert.Empty(c.Confirm());
    }

    [Fact]
    public void AskDannConfirm_LiefertDieIdsGenauEinmal()
    {
        var c = new DeleteConfirmation();
        c.Ask(["a", "b", "A"]);
        Assert.True(c.IsPending);
        Assert.Equal("2 Aufnahmen in den Papierkorb verschieben?", c.Question);
        Assert.Equal(["a", "b"], c.Confirm());
        Assert.False(c.IsPending);
        Assert.Empty(c.Confirm());
    }

    [Fact]
    public void Cancel_VerwirftDieFrage()
    {
        var c = new DeleteConfirmation();
        c.Ask(["a"]);
        Assert.Equal("1 Aufnahme in den Papierkorb verschieben?", c.Question);
        c.Cancel();
        Assert.Empty(c.Confirm());
    }

    [Fact]
    public void AskOhneIds_WirdNichtPending()
    {
        var c = new DeleteConfirmation();
        c.Ask([]);
        Assert.False(c.IsPending);
    }
}

public class CaptureFilterTests
{
    [Theory]
    [InlineData("2026-11-06_09h00_00", "6. November 2026", "november", true)]
    [InlineData("2026-11-06_09h00_00", "6. November 2026", "11-06", true)]
    [InlineData("2026-11-13_10h00_00", "Heute", "heute", true)]
    [InlineData("Fehlerdialog", "Heute", "FEHLER", true)]
    [InlineData("2026-11-06_09h00_00", "6. November 2026", "oktober", false)]
    [InlineData("x", "Heute", "", true)]
    [InlineData("x", "Heute", "  ", true)]
    [InlineData("x", "Heute", null, true)]
    public void Matches(string id, string label, string? query, bool expected) =>
        Assert.Equal(expected, CaptureFilter.Matches(id, label, query));
}

public class CaptureNamesTests
{
    [Fact]
    public void GleicherNameUndFreierNameSindOk()
    {
        Assert.Null(CaptureNames.Validate("a", "a", _ => true));
        Assert.Null(CaptureNames.Validate("a", "b", _ => false));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a/b")]
    [InlineData("..x")]
    [InlineData("CON")]
    public void UngültigeNamenBekommenEineDeutscheMeldung(string name) =>
        Assert.NotNull(CaptureNames.Validate("a", name, _ => false));

    [Fact]
    public void VorhandenerName_WirdAbgelehnt() =>
        Assert.Contains("existiert bereits", CaptureNames.Validate("a", "b", n => n == "b"));
}
