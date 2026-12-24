using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Spruce.Core.Storage;

namespace Spruce.App.Workspace;

/// <summary>A decoded, frozen preview; Image is null when there is no usable thumbnail.</summary>
public sealed record ThumbnailData(BitmapSource? Image);

/// <summary>
/// Creates (when missing) and decodes thumbnails strictly off the UI thread, three at a time,
/// and keeps the most recently used ones in a small LRU cache so scrolling back is instant.
/// </summary>
public static class ThumbnailLoader
{
    private const int CacheCapacity = 120;

    private static readonly SemaphoreSlim Gate = new(3);
    private static readonly object CacheLock = new();
    private static readonly Dictionary<string, LinkedListNode<(string Key, ThumbnailData Data)>> Map = new();
    private static readonly LinkedList<(string Key, ThumbnailData Data)> Order = new();

    /// <summary>Null when <paramref name="stillWanted"/> turned false before work started; otherwise data (Image null = no usable thumbnail).</summary>
    public static async Task<ThumbnailData?> LoadAsync(WorkspaceStore store, string id, string imagePath, Func<bool> stillWanted)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!stillWanted()) return null;
            return await Task.Run(() => Load(store, id, imagePath)).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static ThumbnailData Load(WorkspaceStore store, string id, string imagePath)
    {
        try
        {
            var stamp = File.GetLastWriteTimeUtc(imagePath).Ticks;
            var key = $"{imagePath}|{stamp}";
            if (TryGet(key, out var cached)) return cached;

            // ThumbnailPath regenerates the JPEG when the PNG is newer, so an edited capture gets a fresh preview.
            var thumbPath = store.ThumbnailPath(id);
            if (thumbPath is null) return new ThumbnailData(null);

            using var stream = OpenShared(thumbPath);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();
            var data = new ThumbnailData(frame);
            Put(key, data); // only real pictures are cached: a failure or missing file is retried next time
            return data;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            AppLog.Error($"Vorschaubild für {id} konnte nicht geladen werden", ex);
            return new ThumbnailData(null);
        }
    }

    /// <summary>Opens for reading without blocking rename, delete or sync clients.</summary>
    public static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>Drops every cached picture (the window closed).</summary>
    public static void Clear()
    {
        lock (CacheLock)
        {
            Map.Clear();
            Order.Clear();
        }
    }

    /// <summary>Width and height from the 24-byte PNG header only; (0, 0) when unreadable or not a PNG.</summary>
    public static Task<(int Width, int Height)> ReadPngSizeAsync(string path) => Task.Run(() =>
    {
        try
        {
            var header = new byte[24];
            using var stream = OpenShared(path);
            if (stream.Read(header, 0, 24) < 24 || header[1] != (byte)'P' || header[2] != (byte)'N' || header[3] != (byte)'G') return (0, 0);
            return (ReadInt(header, 16), ReadInt(header, 20));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (0, 0);
        }

        static int ReadInt(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
    });

    private static bool TryGet(string key, out ThumbnailData data)
    {
        lock (CacheLock)
        {
            if (Map.TryGetValue(key, out var node))
            {
                Order.Remove(node);
                Order.AddFirst(node);
                data = node.Value.Data;
                return true;
            }
        }
        data = null!;
        return false;
    }

    private static void Put(string key, ThumbnailData data)
    {
        lock (CacheLock)
        {
            if (Map.TryGetValue(key, out var existing))
            {
                Order.Remove(existing);
                Map.Remove(key);
            }
            Map[key] = Order.AddFirst((key, data));
            while (Order.Count > CacheCapacity)
            {
                Map.Remove(Order.Last!.Value.Key);
                Order.RemoveLast();
            }
        }
    }
}
