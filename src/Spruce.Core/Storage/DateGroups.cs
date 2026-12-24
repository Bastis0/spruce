using System.Globalization;

namespace Spruce.Core.Storage;

/// <summary>Groups captures under "Heute", "Gestern" and German long dates, by local calendar day.</summary>
public static class DateGroups
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static string LabelFor(DateTimeOffset taken, DateTimeOffset today)
    {
        var day = taken.ToLocalTime().Date;
        var now = today.ToLocalTime().Date;
        if (day == now) return "Heute";
        if (day == now.AddDays(-1)) return "Gestern";
        return day.ToString("d. MMMM yyyy", German);
    }

    /// <summary>Consecutive items with the same label form one group; order is kept, so newest-first input stays newest-first. Never yields empty groups.</summary>
    public static IReadOnlyList<(string Label, IReadOnlyList<CaptureItem> Items)> Group(IEnumerable<CaptureItem> items, DateTimeOffset today)
    {
        var groups = new List<(string Label, List<CaptureItem> Items)>();
        foreach (var item in items)
        {
            var label = LabelFor(item.TakenAt, today);
            if (groups.Count > 0 && groups[^1].Label == label) groups[^1].Items.Add(item);
            else groups.Add((label, [item]));
        }
        return groups.Select(g => (g.Label, (IReadOnlyList<CaptureItem>)g.Items)).ToList();
    }
}
