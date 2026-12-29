using System.Text;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Imaging;

namespace Spruce.Core.Storage;

/// <summary>
/// The captures of one workspace: PNG files plus hidden sidecars (.spruce) and thumbnails (.thumbs).
/// <paramref name="remover"/> decides what <see cref="Delete"/> does with the files (the app: Recycle Bin); default is a permanent delete.
/// </summary>
public sealed class WorkspaceStore(PathLayout layout, string workspace, IFileRemover? remover = null)
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>
    /// Serialises every operation that creates, moves or removes capture files, across all instances: the app holds several
    /// stores on the same folder (collection window, capture flow, editor) and runs them on background tasks. Without it,
    /// <see cref="RemoveOrphans"/> could take the companions that <see cref="Duplicate"/> or <see cref="Rename"/> have just
    /// written but whose PNG is not there yet.
    /// </summary>
    private static readonly object Gate = new();

    private const string SidecarExtension = ".json";
    private const string OriginalExtension = ".src.png";
    private const string ThumbExtension = ".jpg";
    private readonly IFileRemover remover = remover ?? PermanentFileRemover.Instance;

    /// <summary>Writes only the PNG; sidecar and original are created on first edit (<see cref="GetOrCreateSidecar"/>).</summary>
    public string Add(SKBitmap bitmap, DateTimeOffset takenAt) => Add(PngExporter.Encode(bitmap), takenAt);

    /// <summary>Like <see cref="Add(SKBitmap, DateTimeOffset)"/> with an already encoded PNG (<see cref="PngExporter.Encode"/>), so the caller can reuse the bytes.</summary>
    public string Add(byte[] png, DateTimeOffset takenAt)
    {
        ArgumentNullException.ThrowIfNull(png);
        lock (Gate)
        {
            layout.EnsureWorkspace(workspace);
            // all companions count, like in Duplicate: a left-over sidecar must never become the annotations of a new capture
            var id = CaptureId.MakeUnique(CaptureId.FromTimestamp(takenAt), c => Companions(c).Any(File.Exists));
            TryDeleteThumbnail(id); // a cache file under this name would belong to a different picture
            FileWriter.WriteAtomic(layout.ImagePath(workspace, id), png);
            return id;
        }
    }

    /// <summary>Newest first. Goes over the PNG files only, so entries vanish when the image is removed outside Spruce.</summary>
    public IReadOnlyList<CaptureItem> List()
    {
        var items = new List<CaptureItem>();
        try
        {
            var dir = layout.WorkspaceDir(workspace);
            if (!Directory.Exists(dir)) return items;
            foreach (var path in Directory.EnumerateFiles(dir, "*.png"))
            {
                try
                {
                    var id = Path.GetFileNameWithoutExtension(path);
                    if (id.StartsWith('.')) continue;
                    var takenAt = CaptureId.TryParseTimestamp(id, out var parsed)
                        ? parsed
                        : new DateTimeOffset(File.GetCreationTime(path));
                    items.Add(new CaptureItem(id, path, takenAt, File.Exists(layout.SidecarPath(workspace, id))));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // one broken or locked file must not hide the others
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // directory vanished or is unreadable: show what we have
        }
        return items.OrderByDescending(i => i.TakenAt).ThenByDescending(i => CaptureId.Sequence(i.Id)).ThenByDescending(i => i.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Reads the sidecar; if there is none, copies the PNG to .src.png and creates an empty document.
    /// An unreadable sidecar is never replaced: the exception propagates.
    /// </summary>
    public AnnotationDocument GetOrCreateSidecar(string id)
    {
        lock (Gate)
        {
            var sidecar = layout.SidecarPath(workspace, id);
            if (File.Exists(sidecar))
                return AnnotationJson.Deserialize(File.ReadAllText(sidecar, Utf8NoBom));

            layout.EnsureWorkspace(workspace);
            var original = EnsureOriginal(id);

            var doc = new AnnotationDocument { Source = Path.GetFileName(original) };
            FileWriter.WriteAtomic(sidecar, Utf8NoBom.GetBytes(AnnotationJson.Serialize(doc)));
            return doc;
        }
    }

    /// <summary>Overwrites the flattened PNG and the sidecar, and drops the now stale thumbnail.</summary>
    public void SaveEdited(string id, AnnotationDocument doc, SKBitmap flattened) => SaveEdited(id, doc, PngExporter.Encode(flattened));

    /// <summary>
    /// Like <see cref="SaveEdited(string, AnnotationDocument, SKBitmap)"/> with an already encoded PNG. The JSON (the source of
    /// truth) is written before the PNG, so a failure in between leaves an editable capture whose picture is merely out of date.
    /// </summary>
    public void SaveEdited(string id, AnnotationDocument doc, byte[] flattenedPng)
    {
        ArgumentNullException.ThrowIfNull(flattenedPng);
        lock (Gate)
        {
            layout.EnsureWorkspace(workspace);
            EnsureOriginal(id); // the unedited image must survive the overwrite below
            FileWriter.WriteAtomic(layout.SidecarPath(workspace, id), Utf8NoBom.GetBytes(AnnotationJson.Serialize(doc)));
            FileWriter.WriteAtomic(layout.ImagePath(workspace, id), flattenedPng);
            TryDeleteThumbnail(id);
        }
    }

    /// <summary>
    /// Copies a capture — picture, original and annotations — under the next free name of the same second ("…_2", "…_3"),
    /// so it sorts right next to its source; the copy is fully editable and independent. Companions are written first and
    /// the PNG last; when anything fails, the files already written are removed and the exception propagates. An unreadable
    /// sidecar is copied byte for byte (the copy then opens read-only, like the source). Returns the new id.
    /// </summary>
    public string Duplicate(string id)
    {
        if (!WorkspaceRegistry.IsValidName(id))
            throw new ArgumentException($"\"{id}\" ist kein gültiger Dateiname.", nameof(id));
        var image = layout.ImagePath(workspace, id);
        if (!File.Exists(image))
            throw new FileNotFoundException("Die Aufnahme existiert nicht.", image);

        lock (Gate) return DuplicateLocked(id, image);
    }

    private string DuplicateLocked(string id, string image)
    {
        var newId = CaptureId.MakeUnique(CaptureId.CopyBase(id), c => Companions(c).Any(File.Exists));
        var written = new List<string>();
        try
        {
            var original = layout.OriginalPath(workspace, id);
            if (File.Exists(original)) Write(layout.OriginalPath(workspace, newId), File.ReadAllBytes(original));

            var sidecar = layout.SidecarPath(workspace, id);
            if (File.Exists(sidecar)) Write(layout.SidecarPath(workspace, newId), CopiedSidecar(sidecar, newId));

            Write(layout.ImagePath(workspace, newId), File.ReadAllBytes(image)); // last: the capture exists from here on
        }
        catch
        {
            foreach (var path in written)
            {
                try { File.Delete(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* the original exception tells */ }
            }
            throw;
        }
        return newId;

        void Write(string path, byte[] bytes)
        {
            FileWriter.WriteAtomic(path, bytes);
            written.Add(path);
        }
    }

    /// <summary>The source's sidecar pointing at the copy's original; unreadable sidecars are copied unchanged.</summary>
    private byte[] CopiedSidecar(string sidecar, string newId)
    {
        var raw = File.ReadAllBytes(sidecar);
        try
        {
            var doc = AnnotationJson.Deserialize(Utf8NoBom.GetString(raw));
            doc.Source = Path.GetFileName(layout.OriginalPath(workspace, newId));
            return Utf8NoBom.GetBytes(AnnotationJson.Serialize(doc));
        }
        catch (UnsupportedFormatException)
        {
            return raw;
        }
    }

    /// <summary>
    /// Renames the picture together with its original and sidecar, all or nothing: the companions move first and the PNG
    /// last; when a move fails, the files already moved go back and the exception propagates. The thumbnail is a cache and
    /// is dropped (it regenerates under the new name).
    /// </summary>
    public void Rename(string id, string newId)
    {
        if (!WorkspaceRegistry.IsValidName(id))
            throw new ArgumentException($"\"{id}\" ist kein gültiger Dateiname.", nameof(id));
        if (!WorkspaceRegistry.IsValidName(newId))
            throw new ArgumentException($"\"{newId}\" ist kein gültiger Dateiname.", nameof(newId));
        lock (Gate) RenameLocked(id, newId);
    }

    private void RenameLocked(string id, string newId)
    {
        var pairs = Companions(id).Zip(Companions(newId), (from, to) => (from, to)).ToArray();
        if (pairs.Any(p => File.Exists(p.to)))
            throw new ArgumentException($"Es existiert bereits eine Aufnahme mit dem Namen \"{newId}\".", nameof(newId));
        var image = layout.ImagePath(workspace, id);
        if (!File.Exists(image))
            throw new FileNotFoundException("Die Aufnahme existiert nicht.", image);

        var moved = new List<(string From, string To)>();
        try
        {
            foreach (var (from, to) in pairs) // companions first, the PNG last
            {
                if (!File.Exists(from)) continue;
                File.Move(from, to);
                moved.Add((from, to));
            }
        }
        catch
        {
            for (var i = moved.Count - 1; i >= 0; i--)
            {
                try { File.Move(moved[i].To, moved[i].From); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* the original exception tells */ }
            }
            throw;
        }
        TryDeleteThumbnail(id);
        TryDeleteThumbnail(newId); // an orphaned cache file under the new name would show a stale picture
    }

    /// <summary>
    /// Removes the capture through the remover (the app: Recycle Bin): original first, then the sidecar, the PNG last. A
    /// failure therefore never leaves a sidecar without its picture, nor an editable original without its annotations
    /// (a PNG with sidecar but no original opens read-only). The thumbnail is a cache and is deleted for good.
    /// </summary>
    public void Delete(string id)
    {
        lock (Gate)
        {
            TryDeleteThumbnail(id);
            foreach (var path in Companions(id))
                if (File.Exists(path)) remover.Remove(path);
        }
    }

    /// <summary>
    /// Clears up after captures whose PNG is gone (deleted or renamed in Explorer): their original and sidecar in .spruce go
    /// through the remover (the app: Recycle Bin, so the annotations can still be restored), their thumbnail is deleted for
    /// good. Only file names Spruce itself writes are touched; temporary files (leading dot) and anything else stay. A file
    /// that cannot be removed is skipped. Returns the ids that were cleared up.
    /// </summary>
    public IReadOnlyList<string> RemoveOrphans()
    {
        var cleared = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        lock (Gate)
        {
            var dir = layout.WorkspaceDir(workspace);
            if (!Directory.Exists(dir)) return [];

            foreach (var (path, id) in OwnFiles(layout.SidecarDir(workspace), OriginalExtension, SidecarExtension))
            {
                if (File.Exists(layout.ImagePath(workspace, id))) continue;
                try
                {
                    remover.Remove(path);
                    cleared.Add(id);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // locked or vanished: try again next time
                }
            }

            foreach (var (path, id) in OwnFiles(layout.ThumbsDir(workspace), ThumbExtension))
            {
                if (File.Exists(layout.ImagePath(workspace, id))) continue;
                try
                {
                    DeleteIfExists(path);
                    cleared.Add(id);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // a cache: try again next time
                }
            }
        }
        return cleared.ToList();
    }

    /// <summary>
    /// Files in <paramref name="dir"/> named "&lt;id&gt;&lt;extension&gt;" for one of the extensions (longest first, so
    /// ".src.png" wins over a shorter match) and a valid capture name; temp files and foreign names are left out.
    /// </summary>
    private static List<(string Path, string Id)> OwnFiles(string dir, params string[] extensions)
    {
        var found = new List<(string, string)>();
        try
        {
            if (!Directory.Exists(dir)) return found;
            foreach (var path in Directory.EnumerateFiles(dir))
            {
                var name = Path.GetFileName(path);
                var extension = extensions.OrderByDescending(e => e.Length)
                    .FirstOrDefault(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
                if (extension is null) continue;
                var id = name[..^extension.Length];
                if (WorkspaceRegistry.IsValidName(id)) found.Add((path, id));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // unreadable folder: nothing to clear up now
        }
        return found;
    }

    /// <summary>Path of the up-to-date thumbnail; (re)creates it when missing or older than the PNG. Null when the image is missing or cannot be decoded.</summary>
    public string? ThumbnailPath(string id)
    {
        var thumb = layout.ThumbPath(workspace, id);
        var image = layout.ImagePath(workspace, id);
        return File.Exists(image) && ThumbnailCache.Ensure(image, thumb) ? thumb : null;
    }

    /// <summary>Makes sure .src.png exists (atomic copy of the current PNG) and returns its path. Never overwrites.</summary>
    private string EnsureOriginal(string id)
    {
        var original = layout.OriginalPath(workspace, id);
        if (!File.Exists(original))
            FileWriter.WriteAtomic(original, File.ReadAllBytes(layout.ImagePath(workspace, id)));
        return original;
    }

    /// <summary>The files of a capture besides the thumbnail, in the order they are moved and removed: the PNG last.</summary>
    private string[] Companions(string id) =>
    [
        layout.OriginalPath(workspace, id),
        layout.SidecarPath(workspace, id),
        layout.ImagePath(workspace, id),
    ];

    private void TryDeleteThumbnail(string id)
    {
        try { DeleteIfExists(layout.ThumbPath(workspace, id)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a cache: replaced when it is next needed */ }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

/// <summary>Workspaces are plain directories under Workspaces/.</summary>
public static class WorkspaceRegistry
{
    public const string DefaultWorkspace = "Standard";

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static IReadOnlyList<string> List(PathLayout l)
    {
        l.EnsureWorkspace(DefaultWorkspace);
        return Directory.EnumerateDirectories(l.WorkspacesRoot)
            .Select(d => Path.GetFileName(d))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void Create(PathLayout l, string name)
    {
        if (!IsValidName(name))
            throw new ArgumentException($"\"{name}\" ist kein gültiger Name für einen Arbeitsbereich.", nameof(name));
        l.EnsureWorkspace(name);
    }

    /// <summary>A usable single file-system name: no separators, no "..", no invalid or reserved names.</summary>
    internal static bool IsValidName(string? name) => NameProblem(name) is null;

    // The Windows list on every system (not Path.GetInvalidFileNameChars): workspaces are copied between Windows and Linux.
    // Control characters (below the space) are rejected as well.
    private static readonly char[] ForbiddenNameChars = ['"', '<', '>', '|', ':', '*', '?', '\\', '/'];

    /// <summary>Why <paramref name="name"/> cannot be a workspace name, as a German sentence for the settings window; null when it is fine.</summary>
    public static string? NameProblem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Bitte einen Namen eingeben.";
        if (name.StartsWith('.')) return "Der Name darf nicht mit einem Punkt beginnen.";
        if (name.Contains("..", StringComparison.Ordinal)) return "Der Name darf „..“ nicht enthalten.";
        if (name.IndexOfAny(ForbiddenNameChars) >= 0 || name.Any(c => c < ' '))
            return "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).";
        if (name.EndsWith('.') || name.EndsWith(' ')) return "Der Name darf nicht mit Punkt oder Leerzeichen enden.";
        var stem = name.Split('.')[0].TrimEnd();
        if (ReservedNames.Contains(stem)) return $"„{stem}“ ist ein von Windows reservierter Name.";
        return null;
    }
}
