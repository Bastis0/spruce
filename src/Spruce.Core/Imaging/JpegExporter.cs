using SkiaSharp;

namespace Spruce.Core.Imaging;

/// <summary>JPEG writer for "Speichern unter": quality 92, transparent areas turn white because JPEG has no alpha.</summary>
public static class JpegExporter
{
    public const int Quality = 92;

    public static byte[] Encode(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using var flat = new SKBitmap(new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(flat))
        {
            canvas.Clear(SKColors.White);
            using var image = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions());
        }
        using var picture = SKImage.FromBitmap(flat);
        using var data = picture.Encode(SKEncodedImageFormat.Jpeg, Quality)
            ?? throw new InvalidOperationException("JPEG encoding failed.");
        return data.ToArray();
    }

    /// <summary>Writes atomically: temp file in the target directory, then move over the destination.</summary>
    public static void Write(SKBitmap bitmap, string path)
    {
        var bytes = Encode(bitmap);
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(dir);
        var temp = Path.Combine(dir, $".{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
