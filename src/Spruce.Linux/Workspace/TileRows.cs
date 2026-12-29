namespace Spruce.Linux.Workspace;

/// <summary>One line of the gallery. The first line of a date group carries its header.</summary>
public sealed class TileRow(string? header, int count, IReadOnlyList<CaptureViewModel> tiles)
{
    public string? Header { get; } = header;
    public int Count { get; } = count;
    public IReadOnlyList<CaptureViewModel> Tiles { get; } = tiles;
    public bool HasHeader => Header is not null;

    /// <summary>Unchanged rows stay where they are, so scrolling and focus survive a reload.</summary>
    public bool SameAs(TileRow other) => Header == other.Header && Count == other.Count && Tiles.SequenceEqual(other.Tiles);
}

/// <summary>
/// Cuts the flat list into the lines the window shows. The list builds only the visible lines, which keeps a folder with
/// thousands of captures quick to open.
/// </summary>
public static class TileRows
{
    public static List<TileRow> Build(IReadOnlyList<CaptureViewModel> items, int columns)
    {
        var rows = new List<TileRow>();
        for (var i = 0; i < items.Count;)
        {
            var header = items[i].IsFirstInGroup ? items[i].GroupLabel : null;
            var count = header is null ? 0 : items[i].GroupCount;
            var tiles = new List<CaptureViewModel> { items[i++] };
            while (i < items.Count && tiles.Count < columns && !items[i].IsFirstInGroup) tiles.Add(items[i++]);
            rows.Add(new TileRow(header, count, tiles));
        }
        return rows;
    }

    /// <summary>
    /// The index next to <paramref name="from"/>: <paramref name="dx"/> steps through the list, <paramref name="dy"/> goes
    /// to the same column (or the last tile) of the line above or below. Stays when there is none.
    /// </summary>
    public static int Neighbour(IReadOnlyList<TileRow> rows, int from, int dx, int dy)
    {
        var total = rows.Sum(r => r.Tiles.Count);
        if (dy == 0) return Math.Clamp(from + dx, 0, total - 1);
        var start = 0;
        var row = 0;
        while (from >= start + rows[row].Tiles.Count) start += rows[row++].Tiles.Count;
        var target = row + dy;
        if (target < 0 || target >= rows.Count) return from;
        var targetStart = rows.Take(target).Sum(r => r.Tiles.Count);
        return targetStart + Math.Min(from - start, rows[target].Tiles.Count - 1);
    }
}
