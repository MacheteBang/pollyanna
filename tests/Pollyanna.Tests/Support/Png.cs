using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Pollyanna.Tests.Support;

/// <summary>Just enough PNG reading for the icon tests: the header's size and the top row of pixels.</summary>
static class Png
{
    /// <summary>The PNG header's width and height, big-endian at bytes 16 and 20.</summary>
    public static (int Width, int Height) Size(byte[] png) =>
        (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));

    /// <summary>The first row of pixels of an 8-bit RGB or RGBA PNG, as (red, green, blue).</summary>
    public static List<(int, int, int)> TopRow(byte[] png)
    {
        var span = png.AsSpan();
        var (width, _) = Size(png);
        Assert.Equal(8, png[24]);
        var channels = png[25] switch { 2 => 3, 6 => 4, var t => throw new NotSupportedException($"PNG color type {t}") };
        using var idat = new MemoryStream();
        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(span[at..]);
            if (Encoding.ASCII.GetString(png, at + 4, 4) == "IDAT")
                idat.Write(png, at + 8, length);
            at += 12 + length;
        }
        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        var row = new byte[1 + width * channels];
        zlib.ReadExactly(row);
        // Undo the row's filter; the row above the first counts as zeros, so Up adds nothing and Paeth picks the left byte.
        var bytes = row.AsSpan(1);
        for (var i = 0; i < bytes.Length; i++)
        {
            var left = i >= channels ? bytes[i - channels] : 0;
            bytes[i] += (byte)(row[0] switch
            {
                0 or 2 => 0,
                1 or 4 => left,
                3 => left / 2,
                var f => throw new NotSupportedException($"PNG filter {f}"),
            });
        }
        return [.. Enumerable.Range(0, width).Select(x => ((int)row[1 + x * channels], (int)row[2 + x * channels], (int)row[3 + x * channels]))];
    }
}
