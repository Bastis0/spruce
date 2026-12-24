using System.Globalization;
using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Storage;

public class DateGroupsTests
{
    private static DateTimeOffset At(string localTime) =>
        new(DateTime.ParseExact(localTime, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None));

    private static CaptureItem Item(string id, string localTime) => new(id, id + ".png", At(localTime), false);

    [Fact]
    public void HeuteUndGestern_HeißenSo()
    {
        var today = At("2026-11-13 10:00");
        Assert.Equal("Heute", DateGroups.LabelFor(At("2026-11-13 08:00"), today));
        Assert.Equal("Gestern", DateGroups.LabelFor(At("2026-11-12 23:59"), today));
    }

    [Fact]
    public void ÄltereBekommenDasDatum()
    {
        Assert.Equal("6. November 2026", DateGroups.LabelFor(At("2026-11-06 09:00"), At("2026-11-13 10:00")));
    }

    [Fact]
    public void Datum_IstUnabhängigVonDerUiKultur()
    {
        var old = CultureInfo.CurrentCulture;
        var oldUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            Assert.Equal("6. November 2026", DateGroups.LabelFor(At("2026-11-06 09:00"), At("2026-11-13 10:00")));
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
            CultureInfo.CurrentUICulture = oldUi;
        }
    }

    [Fact]
    public void Mitternacht_TrenntHeuteVonGestern()
    {
        var today = At("2026-11-13 00:00");
        Assert.Equal("Heute", DateGroups.LabelFor(At("2026-11-13 00:00"), today));
        Assert.Equal("Gestern", DateGroups.LabelFor(At("2026-11-12 23:59"), today));
    }

    [Fact]
    public void Group_BehältDieReihenfolgeNeuesteZuerst()
    {
        var items = new[]
        {
            Item("a", "2026-11-13 09:00"),
            Item("b", "2026-11-13 08:00"),
            Item("c", "2026-11-12 20:00"),
            Item("d", "2026-11-06 09:00"),
        };
        var groups = DateGroups.Group(items, At("2026-11-13 10:00"));

        Assert.Equal(["Heute", "Gestern", "6. November 2026"], groups.Select(g => g.Label));
        Assert.Equal(["a", "b"], groups[0].Items.Select(i => i.Id));
        Assert.Equal(["c"], groups[1].Items.Select(i => i.Id));
        Assert.Equal(["d"], groups[2].Items.Select(i => i.Id));
    }

    [Fact]
    public void Group_LegtKeineLeerenGruppenAn()
    {
        Assert.Empty(DateGroups.Group([], At("2026-11-13 10:00")));
        var groups = DateGroups.Group([Item("x", "2026-11-01 09:00")], At("2026-11-13 10:00"));
        Assert.Single(groups);
        Assert.Equal("1. November 2026", groups[0].Label);
    }
}
