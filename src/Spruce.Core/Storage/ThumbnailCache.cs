using SkiaSharp;

namespace Spruce.Core.Storage;

/// <summary>Creates and refreshes the JPEG preview of a capture (quality 80, longest edge 480 px, never upscaled).</summary>
internal static class ThumbnailCache
{
    private const int MaxEdge = 480;
    private const int JpegQuality = 80;

    public static bool IsCurrent(string imagePath, string thumbPath) =>
        File.Exists(thumbPath) && File.GetLastWriteTimeUtc(thumbPath) >= File.GetLastWriteTimeUtc(imagePath);

    /// <summary>Makes sure the thumbnail is up to date; returns false when the image cannot be decoded.</summary>
    public static bool Ensure(string imagePath, string thumbPath)
    {
        if (IsCurrent(imagePath, thumbPath)) return true;

        // Shared read: a concurrent save, rename or delete of the PNG must never hit a sharing violation because of us.
        SKBitmap? decoded;
        using (var stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            decoded = SKBitmap.Decode(stream);
        using var source = decoded;
        if (source is null || source.Width == 0 || source.Height == 0) return false;

        var scale = Math.Min(1.0, (double)MaxEdge / Math.Max(source.Width, source.Height));
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));

        // JPEG has no alpha: flatten onto white while scaling.
        using var flat = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(flat))
        {
            canvas.Clear(SKColors.White);
            using var image = SKImage.FromBitmap(source);
            canvas.DrawImage(image, new SKRect(0, 0, width, height),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        using var encoded = SKImage.FromBitmap(flat);
        using var data = encoded.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        if (data is null) return false;

        FileWriter.WriteAtomic(thumbPath, data.ToArray());
        return true;
    }
}
