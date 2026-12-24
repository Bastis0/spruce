using System.Buffers.Binary;
using SkiaSharp;

namespace Spruce.Core.Imaging;

/// <summary>Packed device-independent bitmaps for the clipboard formats CF_DIBV5 and CF_DIB (no file header).</summary>
public static class DibEncoder
{
    private const int V5HeaderSize = 124;
    private const int InfoHeaderSize = 40;
    private const int PixelsPerMeter96Dpi = 3780;
    private const uint BiRgb = 0;
    private const uint BiBitfields = 3;
    private const uint LcsSrgb = 0x73524742; // 'sRGB'
    private const uint LcsGmImages = 4;

    /// <summary>32 bpp BITMAPV5HEADER, BGRA bitfields, straight (un-premultiplied) alpha, bottom-up rows.</summary>
    public static byte[] ToDibV5(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var width = bitmap.Width;
        var height = bitmap.Height;
        var stride = width * 4;
        var pixels = ReadBgra(bitmap, SKAlphaType.Unpremul);

        var dib = new byte[V5HeaderSize + stride * height];
        var h = dib.AsSpan();
        WriteInt(h, 0, V5HeaderSize);
        WriteInt(h, 4, width);
        WriteInt(h, 8, height); // positive = bottom-up
        BinaryPrimitives.WriteInt16LittleEndian(h[12..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(h[14..], 32);
        WriteUInt(h, 16, BiBitfields);
        WriteUInt(h, 20, (uint)(stride * height));
        WriteInt(h, 24, PixelsPerMeter96Dpi);
        WriteInt(h, 28, PixelsPerMeter96Dpi);
        WriteUInt(h, 40, 0x00FF0000); // red mask
        WriteUInt(h, 44, 0x0000FF00); // green mask
        WriteUInt(h, 48, 0x000000FF); // blue mask
        WriteUInt(h, 52, 0xFF000000); // alpha mask
        WriteUInt(h, 56, LcsSrgb);
        WriteUInt(h, 108, LcsGmImages); // bV5Intent

        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(pixels, y * stride, dib, V5HeaderSize + (height - 1 - y) * stride, stride);
        return dib;
    }

    /// <summary>24 bpp BITMAPINFOHEADER, BI_RGB, rows padded to 4 bytes, bottom-up; transparency is composited onto <paramref name="background"/>.</summary>
    public static byte[] ToDib(SKBitmap bitmap, SKColor background)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var width = bitmap.Width;
        var height = bitmap.Height;
        var srcStride = width * 4;
        var rowSize = (width * 3 + 3) & ~3;
        var pixels = ReadBgra(bitmap, SKAlphaType.Premul);

        var dib = new byte[InfoHeaderSize + rowSize * height];
        var h = dib.AsSpan();
        WriteInt(h, 0, InfoHeaderSize);
        WriteInt(h, 4, width);
        WriteInt(h, 8, height);
        BinaryPrimitives.WriteInt16LittleEndian(h[12..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(h[14..], 24);
        WriteUInt(h, 16, BiRgb);
        WriteUInt(h, 20, (uint)(rowSize * height));
        WriteInt(h, 24, PixelsPerMeter96Dpi);
        WriteInt(h, 28, PixelsPerMeter96Dpi);

        for (var y = 0; y < height; y++)
        {
            var src = y * srcStride;
            var dst = InfoHeaderSize + (height - 1 - y) * rowSize;
            for (var x = 0; x < width; x++, src += 4, dst += 3)
            {
                // Premultiplied source over an opaque background: out = src + bg * (1 - a).
                var inverse = 255 - pixels[src + 3];
                dib[dst] = Over(pixels[src], background.Blue, inverse);
                dib[dst + 1] = Over(pixels[src + 1], background.Green, inverse);
                dib[dst + 2] = Over(pixels[src + 2], background.Red, inverse);
            }
        }
        return dib;
    }

    private static byte Over(byte premultiplied, byte background, int inverseAlpha) =>
        (byte)Math.Min(255, premultiplied + (background * inverseAlpha + 127) / 255);

    private static byte[] ReadBgra(SKBitmap bitmap, SKAlphaType alphaType)
    {
        var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Bgra8888, alphaType);
        var buffer = new byte[info.BytesSize];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(buffer, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            using var pixmap = bitmap.PeekPixels();
            if (pixmap is null || !pixmap.ReadPixels(info, handle.AddrOfPinnedObject(), info.RowBytes))
                throw new InvalidOperationException("Could not read bitmap pixels.");
        }
        finally
        {
            handle.Free();
        }
        return buffer;
    }

    private static void WriteInt(Span<byte> span, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], value);

    private static void WriteUInt(Span<byte> span, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(span[offset..], value);
}
