using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Kitbelt.Tools.Ids;

/// <summary>
/// An id of 128 bits like a UUID, written as 26 letters and digits. It starts with the time it was made,
/// so ULIDs sort by time.
/// </summary>
internal static class Ulid
{
    public const int Length = 26;

    // Crockford's Base32: no I, L, O or U, which look like other letters or spell words.
    private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>A new one, with 80 random bits after the time.</summary>
    /// <param name="milliseconds">Since the start of 1970 in UTC.</param>
    public static byte[] New(long milliseconds)
    {
        var bytes = new byte[16];

        BinaryPrimitives.WriteInt64BigEndian(bytes, milliseconds << 16);
        RandomNumberGenerator.Fill(bytes.AsSpan(6));

        return bytes;
    }

    /// <summary>The milliseconds since 1970 that the first 48 bits hold, as in a UUID of version 7.</summary>
    public static long TimeOf(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadInt64BigEndian(bytes) >>> 16;

    public static string Write(ReadOnlySpan<byte> bytes)
    {
        var value = BinaryPrimitives.ReadUInt128BigEndian(bytes);
        Span<char> text = stackalloc char[Length];

        for (var at = Length - 1; at >= 0; at--)
        {
            text[at] = Letters[(int)(value & 31)];
            value >>= 5;
        }

        return new string(text);
    }

    /// <summary>Reads it in small or capital letters, with I and L read as 1 and O as 0.</summary>
    public static byte[]? Read(string text)
    {
        if (text.Length != Length)
        {
            return null;
        }

        UInt128 value = 0;

        for (var at = 0; at < Length; at++)
        {
            var letter = char.ToUpperInvariant(text[at]) switch
            {
                'I' or 'L' => '1',
                'O' => '0',
                var other => other,
            };
            var digit = Letters.IndexOf(letter, StringComparison.Ordinal);

            // 26 letters hold 130 bits, so the first one can only be 0 to 7.
            if (digit < 0 || (at == 0 && digit > 7))
            {
                return null;
            }

            value = (value << 5) | (uint)digit;
        }

        var bytes = new byte[16];
        BinaryPrimitives.WriteUInt128BigEndian(bytes, value);

        return bytes;
    }
}
