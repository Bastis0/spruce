namespace Spruce.Core.Storage;

/// <summary>The gallery search: case-insensitive substring on the capture id and on its date-group label.</summary>
public static class CaptureFilter
{
    public static bool Matches(string id, string groupLabel, string? query)
    {
        var q = query?.Trim();
        if (string.IsNullOrEmpty(q)) return true;
        return id.Contains(q, StringComparison.OrdinalIgnoreCase)
            || groupLabel.Contains(q, StringComparison.OrdinalIgnoreCase);
    }
}
