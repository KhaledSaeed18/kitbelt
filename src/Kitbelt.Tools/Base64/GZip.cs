using System.Buffers.Binary;
using System.IO.Compression;

namespace Kitbelt.Tools.Base64;

/// <summary>Packs text smaller, as web servers and many APIs do before they send it.</summary>
internal static class GZip
{
    /// <summary>A few hundred bytes can unpack to gigabytes, which would freeze the page.</summary>
    public const int MaxUnpacked = 64 * 1024 * 1024;

    private static ReadOnlySpan<byte> Start => [0x1F, 0x8B, 8];

    public static bool IsPacked(byte[] bytes) => bytes.AsSpan().StartsWith(Start);

    public static byte[] Pack(byte[] bytes)
    {
        using var packed = new MemoryStream();

        using (var gzip = new GZipStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(bytes);
        }

        return packed.ToArray();
    }

    /// <exception cref="Base64Mistake">The bytes are broken or cut off, or unpack to too much.</exception>
    public static byte[] Unpack(byte[] bytes)
    {
        using var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var unpacked = new MemoryStream();
        var buffer = new byte[81920];

        try
        {
            int read;

            while ((read = gzip.Read(buffer)) > 0)
            {
                if (unpacked.Length + read > MaxUnpacked)
                {
                    throw new Base64Mistake($"Unpacked, this would be more than {MaxUnpacked / 1024 / 1024} MB.");
                }

                unpacked.Write(buffer, 0, read);
            }
        }
        catch (InvalidDataException)
        {
            throw Broken();
        }

        // .NET stops quietly where the bytes end, but GZip ends with the size it had before packing.
        if (!EndsWithSize(bytes, unpacked.Length) && !HasWholeLastPart(bytes))
        {
            throw Broken();
        }

        return unpacked.ToArray();
    }

    private static bool EndsWithSize(ReadOnlySpan<byte> bytes, long size) =>
        bytes.Length >= 18 && BinaryPrimitives.ReadUInt32LittleEndian(bytes[^4..]) == (uint)size;

    /// <summary>
    /// Several files packed one by one may stand behind each other, as in some logs. The size at the end is
    /// only that of the last one, and nothing says where it starts, so this tries the places that look like it.
    /// </summary>
    private static bool HasWholeLastPart(byte[] bytes)
    {
        const int maxTries = 100;
        var end = bytes.Length;

        for (var tries = 0; tries < maxTries; tries++)
        {
            end = bytes.AsSpan(0, end).LastIndexOf(Start);

            if (end <= 0)
            {
                return false;
            }

            if (EndsWithSize(bytes.AsSpan(end), SizeOf(bytes, end)))
            {
                return true;
            }
        }

        return false;
    }

    /// <returns>-1 when the bytes from there on aren't GZip.</returns>
    private static long SizeOf(byte[] bytes, int start)
    {
        using var gzip = new GZipStream(new MemoryStream(bytes, start, bytes.Length - start), CompressionMode.Decompress);
        var buffer = new byte[81920];
        long size = 0;

        try
        {
            while (gzip.Read(buffer) is > 0 and var read)
            {
                size += read;
            }

            return size;
        }
        catch (InvalidDataException)
        {
            return -1;
        }
    }

    private static Base64Mistake Broken() => new("This is GZip, but it is cut off or broken.");
}
