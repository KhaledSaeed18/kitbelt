using System.Buffers.Binary;

namespace Kitbelt.Core;

/// <summary>Writes ICO files, which hold one picture in several sizes.</summary>
public static class IconFile
{
    private const int Largest = 256;
    private const int Bytes = 4;

    /// <summary>Whether this size belongs in the file as PNG. Old programs only expect that for the largest one.</summary>
    public static bool IsPng(Picture picture) => picture.Width >= Largest;

    /// <summary>One of the smaller sizes, as a bitmap without the header of a file.</summary>
    public static byte[] Entry(Picture picture)
    {
        const int header = 40;
        var (width, height) = (picture.Width, picture.Height);

        // Below the colors, one bit for each pixel says what is clear. Its lines are filled up to four bytes.
        var maskLine = (width + 31) / 32 * 4;
        var entry = new byte[header + (width * height * Bytes) + (maskLine * height)];
        BinaryPrimitives.WriteInt32LittleEndian(entry, header);
        BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(8), height * 2);
        entry[12] = 1;
        entry[14] = 32;

        for (var y = 0; y < height; y++)
        {
            // From the lowest line to the highest one.
            var line = height - 1 - y;

            for (var x = 0; x < width; x++)
            {
                var from = ((y * width) + x) * Bytes;
                var to = header + (((line * width) + x) * Bytes);
                var solid = picture.Pixels[from + 3];
                entry[to + 3] = solid;

                if (solid == 0)
                {
                    entry[header + (width * height * Bytes) + (line * maskLine) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                    continue;
                }

                for (var part = 0; part < 3; part++)
                {
                    // Here the colors aren't darker where it is see-through.
                    entry[to + part] = (byte)Math.Min(byte.MaxValue, ((picture.Pixels[from + part] * 255) + (solid / 2)) / solid);
                }
            }
        }

        return entry;
    }

    /// <param name="entries">What is in the file for each picture, in the same order.</param>
    public static byte[] Write(IReadOnlyList<Picture> pictures, IReadOnlyList<byte[]> entries)
    {
        const int header = 6;
        const int line = 16;
        var start = header + (line * pictures.Count);
        var file = new byte[start + entries.Sum(entry => entry.Length)];
        file[2] = 1;
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(4), (short)pictures.Count);

        for (var at = 0; at < pictures.Count; at++)
        {
            var about = file.AsSpan(header + (at * line), line);

            // 256 doesn't fit into one byte, and is written as 0.
            about[0] = (byte)pictures[at].Width;
            about[1] = (byte)pictures[at].Height;
            about[4] = 1;
            about[6] = 32;
            BinaryPrimitives.WriteInt32LittleEndian(about[8..], entries[at].Length);
            BinaryPrimitives.WriteInt32LittleEndian(about[12..], start);
            entries[at].CopyTo(file, start);
            start += entries[at].Length;
        }

        return file;
    }
}
