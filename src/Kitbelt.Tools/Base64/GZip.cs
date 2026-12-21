using System.Buffers.Binary;
using System.IO.Compression;

namespace Kitbelt.Tools.Base64;

/// <summary>Packs text smaller, as web servers and many APIs do before they send it.</summary>
internal static class GZip
{
    /// <summary>A few hundred bytes can unpack to gigabytes, which would freeze the page.</summary>
    public const int MaxUnpacked = 64 * 1024 * 1024;

    public static bool IsPacked(byte[] bytes) => bytes is [0x1F, 0x8B, 8, ..];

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
                    throw new Base64Mistake($"Unpacked, this would be more than {MaxUnpacked / 1024 / 1024} MB.", 0);
                }

                unpacked.Write(buffer, 0, read);
            }
        }
        catch (InvalidDataException)
        {
            throw Broken();
        }

        // .NET stops quietly where the bytes end, but GZip ends with the size it had before packing.
        if (bytes.Length < 18 || BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(^4)) != (uint)unpacked.Length)
        {
            throw Broken();
        }

        return unpacked.ToArray();
    }

    private static Base64Mistake Broken() => new("This is GZip, but it is cut off or broken.", 0);
}
