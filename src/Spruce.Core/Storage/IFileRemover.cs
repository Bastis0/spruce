namespace Spruce.Core.Storage;

/// <summary>
/// How <see cref="WorkspaceStore.Delete"/> gets rid of a capture's files. The app sends them to the Windows Recycle Bin;
/// Core and its tests delete permanently (<see cref="PermanentFileRemover"/>). Throws when the file could not be removed.
/// </summary>
public interface IFileRemover
{
    void Remove(string path);
}

/// <summary>Deletes for good. The default of <see cref="WorkspaceStore"/>, used where no Recycle Bin is wanted (tests, debug renders).</summary>
public sealed class PermanentFileRemover : IFileRemover
{
    public static readonly PermanentFileRemover Instance = new();

    public void Remove(string path) => File.Delete(path);
}
