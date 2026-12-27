namespace Kitbelt.Tools.Qr;

/// <summary>How much of a code can be damaged or covered: about 7, 15, 25 and 30 percent.</summary>
internal enum QrLevel
{
    Low,
    Medium,
    Quartile,
    High,
}

/// <summary>The bytes that repair a damaged code (Reed-Solomon), and how the standard spreads them.</summary>
internal static class QrCorrection
{
    // For each level, and for the versions 1 to 40 (ISO/IEC 18004, table 9).
    private static readonly byte[][] PerBlock =
    [
        [7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
        [13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
    ];

    private static readonly byte[][] Blocks =
    [
        [1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
        [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
        [1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
        [1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
    ];

    /// <summary>How many bytes of text fit.</summary>
    public static int RoomIn(int version, QrLevel level)
    {
        var (each, blocks) = Of(version, level);
        return (AllBytesIn(version) - (each * blocks));
    }

    /// <summary>All bytes of a code, those of the text and those that repair it.</summary>
    public static int AllBytesIn(int version)
    {
        // What the squares in the corners, the lines between them and the small squares leave free.
        var bits = (((16 * version) + 128) * version) + 64;

        if (version >= 2)
        {
            var small = (version / 7) + 2;
            bits -= (((25 * small) - 10) * small) - 55;
        }

        return (bits - (version >= 7 ? 36 : 0)) / 8;
    }

    /// <summary>
    /// Cuts the text into blocks and adds what repairs each one. Then they take turns, so that a stain takes a
    /// little from all of them.
    /// </summary>
    public static byte[] Add(byte[] text, int version, QrLevel level)
    {
        var (each, count) = Of(version, level);
        var all = AllBytesIn(version);
        var shorter = count - (all % count);
        var length = (all / count) - each;
        var divisor = Divisor(each);
        var blocks = new List<(byte[] Text, byte[] Repair)>();

        for (int at = 0, block = 0; block < count; block++)
        {
            var part = text.AsSpan(at, length + (block < shorter ? 0 : 1)).ToArray();
            blocks.Add((part, Remainder(part, divisor)));
            at += part.Length;
        }

        return
        [
            .. Enumerable.Range(0, length + 1).SelectMany(at => blocks.Where(block => at < block.Text.Length).Select(block => block.Text[at])),
            .. Enumerable.Range(0, each).SelectMany(at => blocks.Select(block => block.Repair[at])),
        ];
    }

    public static (int Each, int Blocks) Of(int version, QrLevel level) =>
        (PerBlock[(int)level][version - 1], Blocks[(int)level][version - 1]);

    internal static byte[] Remainder(byte[] text, byte[] divisor)
    {
        var rest = new byte[divisor.Length];

        foreach (var part in text)
        {
            var factor = (byte)(part ^ rest[0]);
            Array.Copy(rest, 1, rest, 0, rest.Length - 1);
            rest[^1] = 0;

            for (var at = 0; at < rest.Length; at++)
            {
                rest[at] ^= Multiply(divisor[at], factor);
            }
        }

        return rest;
    }

    internal static byte[] Divisor(int length)
    {
        var divisor = new byte[length];
        divisor[^1] = 1;
        byte root = 1;

        for (var step = 0; step < length; step++)
        {
            for (var at = 0; at < length; at++)
            {
                divisor[at] = Multiply(divisor[at], root);

                if (at + 1 < length)
                {
                    divisor[at] ^= divisor[at + 1];
                }
            }

            root = Multiply(root, 2);
        }

        return divisor;
    }

    /// <summary>In the field of 256 numbers that the standard uses.</summary>
    internal static byte Multiply(byte first, byte second)
    {
        var product = 0;

        for (var bit = 7; bit >= 0; bit--)
        {
            product = (product << 1) ^ ((product >> 7) * 0x11D);
            product ^= ((second >> bit) & 1) * first;
        }

        return (byte)product;
    }
}
