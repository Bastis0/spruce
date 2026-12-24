using System.Buffers.Binary;
using System.Text;

namespace Spruce.Core.Imaging;

/// <summary>Reads and writes the pHYs (physical pixel size) chunk of PNG files, working purely on bytes.</summary>
public static class PngMetadata
{
    const double InchesPerMeter = 39.3701;
    static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Returns a copy of the PNG with exactly one pHYs chunk (before the first IDAT) for the given dpi.</summary>
    public static byte[] SetDpi(byte[] png, int dpi)
    {
        ArgumentNullException.ThrowIfNull(png);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(dpi, 0);
        RequireSignature(png);

        var ppm = (uint)Math.Round(dpi * InchesPerMeter);
        var chunk = BuildPhysChunk(ppm);

        using var output = new MemoryStream(png.Length + chunk.Length);
        output.Write(png, 0, Signature.Length);
        var inserted = false;
        foreach (var (type, start, end) in Chunks(png))
        {
            if (type == "pHYs") continue;
            if (type == "IDAT" && !inserted)
            {
                output.Write(chunk);
                inserted = true;
            }
            output.Write(png, start, end - start);
        }
        if (!inserted) throw new ArgumentException("PNG contains no IDAT chunk.", nameof(png));
        return output.ToArray();
    }

    /// <summary>Returns the dpi stored in the pHYs chunk (meter unit), or null when there is none.</summary>
    public static int? ReadDpi(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        RequireSignature(png);
        foreach (var (type, start, end) in Chunks(png))
        {
            if (type != "pHYs") continue;
            var data = start + 8;
            if (end - start - 12 < 9) return null; // malformed pHYs
            if (png[data + 8] != 1) return null;
            var ppm = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(data, 4));
            return (int)Math.Round(ppm / InchesPerMeter);
        }
        return null;
    }

    static void RequireSignature(byte[] png)
    {
        if (png.Length < Signature.Length || !png.AsSpan(0, Signature.Length).SequenceEqual(Signature))
            throw new ArgumentException("Not a PNG file.", nameof(png));
    }

    /// <summary>Enumerates chunks as (type, start offset of length field, end offset after CRC).</summary>
    static IEnumerable<(string Type, int Start, int End)> Chunks(byte[] png)
    {
        var pos = Signature.Length;
        while (pos < png.Length)
        {
            if (pos + 12 > png.Length) throw new ArgumentException("Truncated PNG chunk.", nameof(png));
            var length = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos, 4));
            var end = (long)pos + 12 + length;
            if (end > png.Length) throw new ArgumentException("Truncated PNG chunk.", nameof(png));
            yield return (Encoding.ASCII.GetString(png, pos + 4, 4), pos, (int)end);
            pos = (int)end;
        }
    }

    static byte[] BuildPhysChunk(uint ppm)
    {
        var chunk = new byte[21]; // length(4) + type(4) + data(9) + crc(4)
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(0, 4), 9);
        "pHYs"u8.CopyTo(chunk.AsSpan(4, 4));
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8, 4), ppm);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(12, 4), ppm);
        chunk[16] = 1; // unit: meter
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(17, 4), Crc32(chunk.AsSpan(4, 13)));
        return chunk;
    }

    static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
