using SkiaSharp;

namespace Spruce.Core.Imaging;

/// <summary>The single PNG writer used by every save and clipboard path; stamps the dpi into the file.</summary>
public static class PngExporter
{
    public static byte[] Encode(SKBitmap bitmap, int dpi = 96)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("PNG encoding failed.");
        return PngMetadata.SetDpi(data.ToArray(), dpi);
    }

    /// <summary>Writes atomically (<see cref="Storage.FileWriter.WriteAtomic"/>: temp file in the target directory, then move over the destination).</summary>
    public static void Write(SKBitmap bitmap, string path, int dpi = 96) =>
        Storage.FileWriter.WriteAtomic(path, Encode(bitmap, dpi));
}
