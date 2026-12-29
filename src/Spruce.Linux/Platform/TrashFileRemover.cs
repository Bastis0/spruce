using System.Runtime.InteropServices;
using Spruce.Core.Storage;

namespace Spruce.Linux.Platform;

/// <summary>
/// Sends a capture's files to the trash as freedesktop.org describes it: the home trash for files on the same drive as
/// the user's data, otherwise the drive's own <c>.Trash/$uid</c> or <c>.Trash-$uid</c>. Never deletes for good: when
/// the file cannot be moved, it stays and <see cref="Remove"/> throws.
/// </summary>
/// <param name="dataHome">$XDG_DATA_HOME; the home trash is its "Trash".</param>
/// <param name="mountPointOf">The mount point of an absolute path; replaced in tests.</param>
public sealed class TrashFileRemover(string dataHome, Func<string, string>? mountPointOf = null, int? userId = null) : IFileRemover
{
    private readonly Func<string, string> mountPointOf = mountPointOf ?? MountPoint;

    public void Remove(string path)
    {
        var file = RealDirectory(Path.GetFullPath(path));
        var drive = mountPointOf(file);
        var home = drive == mountPointOf(RealDirectory(Path.GetFullPath(dataHome)));
        string trash;
        try
        {
            if (home) CreatePrivate(trash = Path.Combine(dataHome, "Trash"));
            else trash = DriveTrash(drive);
            if (!home) Require(Prepare(Path.Combine(trash, "files")) && Prepare(Path.Combine(trash, "info")), path);
            else
            {
                CreatePrivate(Path.Combine(trash, "files"));
                CreatePrivate(Path.Combine(trash, "info"));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
        {
            throw new IOException($"Kein Papierkorb für \"{path}\".", ex);
        }
        var files = Path.Combine(trash, "files");
        var info = Path.Combine(trash, "info");

        var (name, record) = Reserve(files, info, Path.GetFileName(file));
        try
        {
            // inside a drive's own trash the path is relative to the drive, so it still fits when mounted elsewhere
            var original = home ? file : Path.GetRelativePath(drive, file);
            using (var writer = new StreamWriter(record))
                writer.Write($"[Trash Info]\nPath={Encode(original)}\nDeletionDate={DateTime.Now:yyyy-MM-dd'T'HH':'mm':'ss}\n");
            File.Move(file, Path.Combine(files, name));
        }
        catch (Exception ex)
        {
            record.Dispose();
            File.Delete(Path.Combine(info, name + ".trashinfo")); // our own note about a file that never arrived
            if (ex is UnauthorizedAccessException) throw new IOException($"\"{path}\" lässt sich nicht in den Papierkorb verschieben.", ex);
            throw;
        }
    }

    /// <summary>Claims a free name by creating its info file; the file and its note share it.</summary>
    private static (string Name, FileStream Record) Reserve(string files, string info, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var n = 1; ; n++)
        {
            var name = n == 1 ? fileName : $"{stem} {n}{extension}";
            if (Path.Exists(Path.Combine(files, name))) continue;
            var record = Path.Combine(info, name + ".trashinfo");
            try { return (name, new FileStream(record, FileMode.CreateNew, FileAccess.Write)); }
            catch (IOException) when (File.Exists(record)) { /* taken: next number */ }
        }
    }

    /// <summary>
    /// The trash folder on a foreign drive. Others may write there, so nothing found is trusted: every folder used has
    /// to be a real directory of our own, never a link.
    /// </summary>
    private string DriveTrash(string drive)
    {
        var uid = userId ?? CurrentUserId();
        var shared = new DirectoryInfo(Path.Combine(drive, ".Trash"));
        // an administrator's shared trash is only safe as a real directory with the sticky bit
        if (shared.Exists && shared.LinkTarget is null && !OperatingSystem.IsWindows() && (shared.UnixFileMode & UnixFileMode.StickyBit) != 0)
        {
            var mine = Path.Combine(shared.FullName, uid.ToString());
            try
            {
                if (Prepare(mine)) return mine;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* fall back to our own */ }
        }
        var own = Path.Combine(drive, ".Trash-" + uid);
        Require(Prepare(own), own);
        return own;
    }

    /// <summary>Creates the folder when missing; true when it is then a real directory owned by us.</summary>
    private bool Prepare(string directory)
    {
        if (new FileInfo(directory).LinkTarget is not null) return false; // before creating: never through a link
        CreatePrivate(directory);
        return OwnerOfDirectory(directory) == (userId ?? CurrentUserId());
    }

    private static void Require(bool safe, string path)
    {
        if (!safe) throw new IOException($"Kein sicherer Papierkorb für \"{path}\": Der Ordner gehört nicht uns oder ist eine Verknüpfung.");
    }

    /// <summary>The owner of a real directory, null for anything else; links are not followed.</summary>
    private static int? OwnerOfDirectory(string path)
    {
        // struct statx has the same layout on every architecture: stx_uid at 20, stx_mode at 28
        const int currentDirectory = -100, doNotFollow = 0x100;
        const uint basicStats = 0x7ff;
        var buffer = new byte[256];
        if (statx(currentDirectory, path, doNotFollow, basicStats, buffer) != 0) return null;
        return (BitConverter.ToUInt16(buffer, 28) & 0xF000) == 0x4000 ? (int)BitConverter.ToUInt32(buffer, 20) : null;
    }

    [DllImport("libc.so.6", SetLastError = true)]
    private static extern int statx(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint mask, byte[] buffer);

    private static void CreatePrivate(string directory)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static string Encode(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    /// <summary>The path with links in its folders resolved, so a linked data folder counts for the drive it is on.</summary>
    private static string RealDirectory(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (parent is null) return path;
        var real = Path.Combine(RealDirectory(parent), Path.GetFileName(path));
        try
        {
            return new DirectoryInfo(real) is { LinkTarget: not null } link && link.ResolveLinkTarget(true) is { } target && Directory.Exists(target.FullName)
                ? target.FullName
                : real;
        }
        catch (IOException) { return real; }
    }

    private static string MountPoint(string path)
    {
        var best = "/";
        if (!File.Exists("/proc/self/mountinfo")) return best;
        foreach (var line in File.ReadLines("/proc/self/mountinfo"))
        {
            var parts = line.Split(' ');
            if (parts.Length < 5) continue;
            var mount = parts[4].Replace("\\040", " ").Replace("\\011", "\t").Replace("\\012", "\n").Replace("\\134", "\\");
            if (mount.Length > best.Length && (path == mount || path.StartsWith(mount + "/", StringComparison.Ordinal))) best = mount;
        }
        return best;
    }

    private static int CurrentUserId()
    {
        var line = File.ReadLines("/proc/self/status").First(l => l.StartsWith("Uid:", StringComparison.Ordinal));
        return int.Parse(line.Split('\t', StringSplitOptions.RemoveEmptyEntries)[1]);
    }
}
