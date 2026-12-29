using System.Globalization;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Capture;

/// <summary>The helper's answer to "show": <c>cancel</c> or <c>select X Y W H</c> in image pixels.</summary>
public static class OverlayProtocol
{
    public static string Write(PixelRect? selection) => selection is { } r
        ? string.Create(CultureInfo.InvariantCulture, $"select {r.X} {r.Y} {r.W} {r.H}")
        : "cancel";

    public static bool TryRead(string? line, out PixelRect? selection)
    {
        selection = null;
        if (line == "cancel") return true;
        var parts = line?.Split(' ');
        if (parts is not ["select", _, _, _, _]) return false;
        var n = new int[4];
        for (var i = 0; i < 4; i++)
            if (!int.TryParse(parts[i + 1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return false;
        if (n[2] <= 0 || n[3] <= 0) return false;
        selection = new PixelRect(n[0], n[1], n[2], n[3]);
        return true;
    }
}
