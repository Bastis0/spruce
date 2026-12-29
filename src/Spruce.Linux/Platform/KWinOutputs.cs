using System.Globalization;
using System.Text.RegularExpressions;

namespace Spruce.Linux.Platform;

/// <summary>One monitor as KWin places it: position and size in logical pixels.</summary>
public sealed record KWinOutput(string Name, int X, int Y, int Width, int Height, double Scale);

/// <summary>
/// The monitors from KWin's <c>supportInformation</c>. That is text meant for people, so anything not understood
/// completely gives nothing, and the capture stays with the one picture of the whole desktop.
/// </summary>
public static partial class KWinOutputs
{
    [GeneratedRegex(@"^Number of Screens: (\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex Count();

    [GeneratedRegex(@"^Screen \d+:\r?\n-*\r?\n?Name: (?<name>[^\r\n]+)\r?\n(?:[^\r\n]+\r?\n)*?Geometry: (?<x>-?\d+),(?<y>-?\d+),(?<w>\d+)x(?<h>\d+)\r?\n(?:[^\r\n]+\r?\n)*?Scale: (?<scale>\d+(?:\.\d+)?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Screen();

    public static IReadOnlyList<KWinOutput> Parse(string supportInformation)
    {
        var screens = Screen().Matches(supportInformation).Select(m => new KWinOutput(m.Groups["name"].Value,
            Number(m, "x"), Number(m, "y"), Number(m, "w"), Number(m, "h"),
            double.Parse(m.Groups["scale"].Value, CultureInfo.InvariantCulture))).ToList();
        var count = Count().Match(supportInformation);
        return count.Success && count.Groups[1].Value == screens.Count.ToString(CultureInfo.InvariantCulture) ? screens : [];
    }

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
}
