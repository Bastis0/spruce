using System.Globalization;

namespace Spruce.Core.Storage;

/// <summary>Capture ids double as file names: local time of the capture, made unique with a numeric suffix.</summary>
public static class CaptureId
{
    private const string TimestampFormat = "yyyy-MM-dd_HH'h'mm_ss";
    private const int TimestampLength = 19;

    public static string FromTimestamp(DateTimeOffset t) =>
        t.ToLocalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture);

    /// <summary>Returns <paramref name="baseId"/>, or baseId_2, baseId_3, ... for the first one that does not exist yet.</summary>
    public static string MakeUnique(string baseId, Func<string, bool> exists)
    {
        var candidate = baseId;
        for (var n = 2; exists(candidate); n++)
            candidate = $"{baseId}_{n}";
        return candidate;
    }

    /// <summary>The name a copy of <paramref name="id"/> is numbered from: the timestamp without its "_N" suffix, or the id itself for other names.</summary>
    public static string CopyBase(string id) => TryParseTimestamp(id, out _) ? id[..TimestampLength] : id;

    /// <summary>Position among captures of the same second: no suffix = 1, "_N" = N, other names = 0.</summary>
    internal static int Sequence(string id)
    {
        if (!TryParseTimestamp(id, out _)) return 0;
        var tail = id[TimestampLength..];
        return tail.Length == 0 ? 1 : int.TryParse(tail.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    /// <summary>Derives the capture time from an id (with optional _N suffix); false for names that do not follow the scheme.</summary>
    internal static bool TryParseTimestamp(string id, out DateTimeOffset takenAt)
    {
        takenAt = default;
        if (id.Length < TimestampLength) return false;
        var head = id[..TimestampLength];
        var tail = id[TimestampLength..];
        if (tail.Length > 0 && !(tail.Length > 1 && tail[0] == '_' && tail[1..].All(char.IsAsciiDigit))) return false;
        if (!DateTime.TryParseExact(head, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return false;
        takenAt = new DateTimeOffset(local);
        return true;
    }
}
