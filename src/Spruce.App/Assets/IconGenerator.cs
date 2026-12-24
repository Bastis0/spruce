#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;

namespace Spruce.App.Assets;

/// <summary>
/// Draws the Spruce icon (a white camera on a fir-green rounded square) and writes it as spruce.ico plus a preview sheet.
/// Start with `Spruce.exe --debug-make-icon spruce.ico icon.png` from a Debug build; the .ico is committed under
/// src/Spruce.App/Assets/ and embedded as a resource. Sizes up to 24 px use a deliberately simpler variant. Not part of release builds.
/// </summary>
internal static class IconGenerator
{
    public static readonly int[] Sizes = [16, 20, 24, 32, 48, 64, 256];
    private static readonly SKColor Fir = SKColor.Parse("#1F5C3A");

    public static void Run(string icoPath, string previewPath)
    {
        var pngs = new List<byte[]>();
        foreach (var size in Sizes)
        {
            using var bitmap = Draw(size);
            using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
            pngs.Add(data.ToArray());
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(icoPath))!);
        File.WriteAllBytes(icoPath, BuildIco(pngs));

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(previewPath))!);
        using var sheet = DrawPreview();
        using var png = SKImage.FromBitmap(sheet).Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(previewPath, png.ToArray());
    }

    /// <summary>One icon image. Up to 24 px: body, hump and a plain lens on whole pixels; from 32 px: ring lens, flash and highlight.</summary>
    public static SKBitmap Draw(int size)
    {
        var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };

        float s = size;
        fill.Color = Fir;
        canvas.DrawRoundRect(new SKRect(0, 0, s, s), s * 0.22f, s * 0.22f, fill);
        fill.Color = SKColors.White;

        if (size <= 24)
        {
            // Whole-pixel geometry keeps the edges crisp: body 3/4 of the width, hump on top, lens a bold disc.
            float L = Snap(s * 0.12f), R = s - L;
            float top = Snap(s * 0.34f), bottom = Snap(s * 0.80f);
            float humpL = Snap(s * 0.30f), humpR = s - humpL, humpTop = Snap(s * 0.19f);
            canvas.DrawRoundRect(new SKRect(humpL, humpTop, humpR, top + 2), s * 0.06f, s * 0.06f, fill);
            canvas.DrawRoundRect(new SKRect(L, top, R, bottom), s * 0.10f, s * 0.10f, fill);
            fill.Color = Fir;
            var cx = s / 2;
            var cy = (top + bottom) / 2;
            canvas.DrawCircle(cx, cy, (bottom - top) * 0.33f, fill);
            if (size >= 24)
            {
                fill.Color = SKColors.White;
                canvas.DrawCircle(cx, cy, (bottom - top) * 0.12f, fill);
            }
            return bitmap;
        }

        {
            float L = s * 0.12f, R = s * 0.88f, top = s * 0.33f, bottom = s * 0.80f;
            canvas.DrawRoundRect(new SKRect(s * 0.31f, s * 0.20f, s * 0.69f, top + s * 0.05f), s * 0.05f, s * 0.05f, fill);
            canvas.DrawRoundRect(new SKRect(L, top, R, bottom), s * 0.08f, s * 0.08f, fill);
            var cx = s / 2;
            var cy = (top + bottom) / 2;
            fill.Color = Fir;
            canvas.DrawCircle(cx, cy, s * 0.185f, fill);          // lens barrel
            fill.Color = SKColors.White;
            canvas.DrawCircle(cx, cy, s * 0.135f, fill);          // glass ring
            fill.Color = Fir;
            canvas.DrawCircle(cx, cy, s * 0.095f, fill);          // glass
            fill.Color = SKColors.White;
            canvas.DrawCircle(cx - s * 0.035f, cy - s * 0.035f, s * 0.028f, fill); // highlight
            fill.Color = Fir;
            canvas.DrawCircle(s * 0.775f, top + s * 0.075f, s * 0.03f, fill);       // flash
        }
        return bitmap;
    }

    private static float Snap(float v) => MathF.Round(v);

    /// <summary>Icon file with PNG-compressed entries (Windows Vista and later).</summary>
    private static byte[] BuildIco(IReadOnlyList<byte[]> images)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((short)0);
        w.Write((short)1);
        w.Write((short)images.Count);
        var offset = 6 + 16 * images.Count;
        for (var i = 0; i < images.Count; i++)
        {
            var size = Sizes[i];
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((short)1);
            w.Write((short)32);
            w.Write(images[i].Length);
            w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) w.Write(image);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Preview sheet: 16, 24, 32, 48, 64 and 256 px on a light and a dark background, plus the 16 px image enlarged 8x.</summary>
    private static SKBitmap DrawPreview()
    {
        int[] shown = [16, 24, 32, 48, 64, 256];
        const int pad = 24, gap = 28, rowHeight = 256 + 2 * pad + 22, magnified = 128;
        var width = pad + magnified + gap + shown.Sum() + gap * (shown.Length - 1) + pad;
        var bitmap = new SKBitmap(new SKImageInfo(width, rowHeight * 2, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        using var text = new SKPaint { IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default, 12);

        (string Name, SKColor Back, SKColor Fore)[] rows = [("hell", SKColor.Parse("#F5F6F5"), SKColor.Parse("#1C1F1D")), ("dunkel", SKColor.Parse("#202124"), SKColor.Parse("#E8EAE8"))];
        for (var r = 0; r < rows.Length; r++)
        {
            var top = r * rowHeight;
            using var back = new SKPaint { Color = rows[r].Back };
            canvas.DrawRect(new SKRect(0, top, width, top + rowHeight), back);
            text.Color = rows[r].Fore;
            var baseline = top + pad + 256 + 18;
            var x = pad;
            using (var small = Draw(16))
            using (var image = SKImage.FromBitmap(small))
            {
                canvas.DrawImage(image, new SKRect(x, top + pad + 256 - magnified, x + magnified, top + pad + 256), new SKSamplingOptions(SKFilterMode.Nearest), null);
            }
            canvas.DrawText("16 px, 8-fach", x, baseline, SKTextAlign.Left, font, text);
            x += magnified + gap;
            foreach (var size in shown)
            {
                using var icon = Draw(size);
                using var image = SKImage.FromBitmap(icon);
                canvas.DrawImage(image, x, top + pad + 256 - size, new SKSamplingOptions(), null);
                canvas.DrawText(size + " px", x, baseline, SKTextAlign.Left, font, text);
                x += size + gap;
            }
        }
        return bitmap;
    }
}
#endif
