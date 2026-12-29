namespace Spruce.Linux;

/// <summary>Where Spruce lives, which is where <c>SpruceData/</c> belongs.</summary>
public static class AppLocation
{
    /// <summary>
    /// The folder of the AppImage file (<c>$APPIMAGE</c>, links resolved). The binary itself runs from a read-only mount,
    /// so its folder (<paramref name="baseDirectory"/>) only counts when Spruce was not started as an AppImage.
    /// </summary>
    public static string ProgramDirectory(string? appImage, string baseDirectory)
    {
        if (string.IsNullOrEmpty(appImage)) return Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory));

        var file = Path.GetFullPath(appImage);
        var target = File.Exists(file) ? File.ResolveLinkTarget(file, returnFinalTarget: true) : null;
        return Path.GetDirectoryName(target?.FullName ?? file)!;
    }

    public static bool IsWritable(string directory)
    {
        try
        {
            using (new FileStream(Path.Combine(directory, ".spruce-write-" + Guid.NewGuid().ToString("N")),
                       FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
