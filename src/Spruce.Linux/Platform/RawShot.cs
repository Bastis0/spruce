using SkiaSharp;

namespace Spruce.Linux.Platform;

/// <summary>The frozen picture as handed to the helper: plain pixels (nothing to encode or decode), or the portal's PNG.</summary>
public static class RawShot
{
    private static ReadOnlySpan<byte> Magic => "SPRAW1\0\0"u8;

    public static void Save(string path, SKBitmap image)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; // it shows the whole screen
        using var file = new FileStream(path, options);
        using var writer = new BinaryWriter(file);
        writer.Write(Magic);
        writer.Write(image.Width);
        writer.Write(image.Height);
        writer.Write(image.RowBytes);
        writer.Write((int)image.ColorType);
        writer.Write((int)image.AlphaType);
        writer.Write(image.GetPixelSpan());
    }

    public static SKBitmap Load(string path)
    {
        using var file = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[8];
        if (file.ReadAtLeast(magic, magic.Length, throwOnEndOfStream: false) < magic.Length || !magic.SequenceEqual(Magic))
        {
            file.Position = 0;
            return SKBitmap.Decode(file) ?? throw new IOException("Bild nicht lesbar: " + path);
        }
        using var reader = new BinaryReader(file);
        var (width, height, rowBytes) = (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        var info = new SKImageInfo(width, height, (SKColorType)reader.ReadInt32(), (SKAlphaType)reader.ReadInt32());
        var image = new SKBitmap();
        try
        {
            if (!image.TryAllocPixels(info, rowBytes)) throw new IOException("Bild nicht lesbar: " + path);
            file.ReadExactly(image.GetPixelSpan());
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }
}
