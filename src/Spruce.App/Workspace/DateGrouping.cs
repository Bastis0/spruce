using System;
using System.Collections.Generic;
using Spruce.Core.Storage;

namespace Spruce.App.Workspace;

/// <summary>Bridges <see cref="DateGroups"/> to the flat, group-labelled list the gallery shows.</summary>
public static class DateGrouping
{
    /// <summary>Items in display order (newest first), each with the label of its date group.</summary>
    public static IReadOnlyList<(string Label, CaptureItem Item)> Flatten(IEnumerable<CaptureItem> items, DateTimeOffset today)
    {
        var flat = new List<(string, CaptureItem)>();
        foreach (var (label, groupItems) in DateGroups.Group(items, today))
            foreach (var item in groupItems)
                flat.Add((label, item));
        return flat;
    }
}
