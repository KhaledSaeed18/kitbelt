using System.Numerics;
using System.Text;

namespace Kitbelt.Tools.Qr;

/// <summary>Reads the text out of the squares of a QR code.</summary>
internal static class QrContent
{
    private const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    private static readonly UTF8Encoding Strict = new(false, throwOnInvalidBytes: true);

    /// <param name="isDark">Its squares, without the free space around.</param>
    /// <returns>Null when it can't be read.</returns>
    public static string? Read(bool[,] isDark)
    {
        var size = isDark.GetLength(0);
        var version = (size - 17) / 4;

        if (Format(isDark, size) is not var (level, mask))
        {
            return null;
        }

        var isFixed = QrCode.FixedIn(version);
        var bytes = new byte[QrCorrection.AllBytesIn(version)];
        var at = 0;

        foreach (var (x, y) in QrCode.Snake(size))
        {
            if (isFixed[x, y] || at >= bytes.Length * 8)
            {
                continue;
            }

            if (isDark[x, y] ^ QrCode.IsTurned(mask, x, y))
            {
                bytes[at / 8] |= (byte)(0x80 >> (at % 8));
            }

            at++;
        }

        return Untangle(bytes, version, level) is { } content ? Text(content, version) : null;
    }

    /// <summary>The level and the mask. They are there twice, and three wrong squares do no harm.</summary>
    private static (QrLevel Level, int Mask)? Format(bool[,] isDark, int size)
    {
        var (first, second) = (0, 0);

        for (var at = 14; at >= 0; at--)
        {
            var (x, y) = at switch { < 6 => (8, at), < 8 => (8, at + 1), 8 => (7, 8), _ => (14 - at, 8) };
            first = (first << 1) | (isDark[x, y] ? 1 : 0);
            second = (second << 1) | (isDark[at < 8 ? size - 1 - at : 8, at < 8 ? 8 : size - 15 + at] ? 1 : 0);
        }

        var best = Enumerable.Range(0, 32)
            .Select(value => (Value: value, Bits: QrCode.FormatBits(value)))
            .Select(one => (one.Value, Wrong: Math.Min(BitOperations.PopCount((uint)(one.Bits ^ first)), BitOperations.PopCount((uint)(one.Bits ^ second)))))
            .MinBy(one => one.Wrong);

        return best.Wrong > 3 ? null : ((best.Value >> 3) switch { 1 => QrLevel.Low, 0 => QrLevel.Medium, 3 => QrLevel.Quartile, _ => QrLevel.High }, best.Value & 7);
    }

    /// <summary>The blocks took turns. This puts each one together again and mends it.</summary>
    private static byte[]? Untangle(byte[] bytes, int version, QrLevel level)
    {
        var (each, count) = QrCorrection.Of(version, level);
        var shorter = count - (bytes.Length % count);
        var length = (bytes.Length / count) - each;
        var blocks = Enumerable.Range(0, count).Select(block => new byte[length + (block < shorter ? 0 : 1) + each]).ToArray();
        var filled = new int[count];
        var at = 0;

        for (var column = 0; column < length + 1 + each; column++)
        {
            for (var block = 0; block < count; block++)
            {
                if (column != length || block >= shorter)
                {
                    blocks[block][filled[block]++] = bytes[at++];
                }
            }
        }

        return blocks.All(block => QrRepair.Mend(block, each)) ? [.. blocks.SelectMany(block => block[..^each])] : null;
    }

    private static string? Text(byte[] bytes, int version)
    {
        var text = new StringBuilder();
        var step = version < 10 ? 0 : version < 27 ? 1 : 2;
        var at = 0;
        var isLatin = false;

        while ((bytes.Length * 8) - at >= 4)
        {
            switch (Take(4))
            {
                case 0:
                    return text.ToString();

                case 1:
                    for (var left = Take(10 + (step * 2)); left > 0; left -= 3)
                    {
                        var digits = Math.Min(3, left);
                        text.Append(Take((digits * 3) + 1).ToString($"D{digits}", System.Globalization.CultureInfo.InvariantCulture));
                    }

                    break;

                case 2:
                    for (var left = Take(9 + (step * 2)); left > 0; left -= 2)
                    {
                        var value = Take(left > 1 ? 11 : 6);

                        if (value >= (left > 1 ? 45 * 45 : 45))
                        {
                            return null;
                        }

                        text.Append(left > 1 ? $"{Capitals[value / 45]}{Capitals[value % 45]}" : $"{Capitals[value]}");
                    }

                    break;

                // One code of several that belong together. Its own part is still worth reading.
                case 3:
                    Take(16);
                    break;

                case 4:
                    var length = Take(step == 0 ? 8 : 16);

                    if (length > ((bytes.Length * 8) - at) / 8)
                    {
                        return null;
                    }

                    text.Append(Decode([.. Enumerable.Range(0, length).Select(_ => (byte)Take(8))], isLatin));
                    break;

                // Which letters the bytes stand for. Only the oldest one needs care, because UTF-8 is tried anyway.
                case 7:
                    var first = Take(8);
                    var charset = first < 0x80 ? first : first < 0xC0 ? ((first & 0x3F) << 8) | Take(8) : ((first & 0x1F) << 16) | Take(16);
                    isLatin = charset is 1 or 3;
                    break;

                case 8:
                    var signs = Take(8 + (step * 2));
                    var japanese = new List<byte>();

                    for (; signs > 0; signs--)
                    {
                        var value = Take(13);
                        var both = ((value / 0xC0) << 8) | (value % 0xC0);
                        both += both < 0x1F00 ? 0x8140 : 0xC140;
                        japanese.Add((byte)(both >> 8));
                        japanese.Add((byte)both);
                    }

                    text.Append(CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetString([.. japanese]));
                    break;

                // The marks of goods in shops. They change nothing about the text.
                case 5:
                    break;

                case 9:
                    Take(8);
                    break;

                default:
                    return null;
            }
        }

        return text.ToString();

        int Take(int count)
        {
            var value = 0;

            for (; count > 0; count--, at++)
            {
                value = (value << 1) | (at < bytes.Length * 8 ? (bytes[at / 8] >> (7 - (at % 8))) & 1 : 0);
            }

            return value;
        }
    }

    private static string Decode(byte[] bytes, bool isLatin)
    {
        if (isLatin)
        {
            return Encoding.Latin1.GetString(bytes);
        }

        try
        {
            return Strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }
}
