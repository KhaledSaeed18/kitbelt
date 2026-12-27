using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Qr;

namespace Kitbelt.Tools.Tests;

/// <summary>
/// Reads a perfect QR code back from its picture, as a phone does. It finds out everything from the squares, and
/// checks the bytes that repair a code, but it repairs nothing.
/// </summary>
internal static class QrReader
{
    private const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    public static (string Text, int Version, QrLevel Level) Read(Picture picture)
    {
        var squares = Squares(picture);
        var size = squares.GetLength(0);
        var version = (size - 17) / 4;
        Assert.Equal(0, (size - 17) % 4);

        var format = 0;

        for (var at = 14; at >= 0; at--)
        {
            var (x, y) = at < 6 ? (8, at) : at < 8 ? (8, at + 1) : at == 8 ? (7, 8) : (14 - at, 8);
            format = (format << 1) | (squares[x, y] ? 1 : 0);
        }

        format ^= 0b101010000010010;
        var level = ((format >> 13) & 3) switch { 1 => QrLevel.Low, 0 => QrLevel.Medium, 3 => QrLevel.Quartile, _ => QrLevel.High };
        var mask = (format >> 10) & 7;
        var isFixed = Fixed(version, size);
        var bits = QrCode.Snake(size)
            .Where(place => !isFixed[place.X, place.Y])
            .Select(place => squares[place.X, place.Y] ^ QrCode.IsTurned(mask, place.X, place.Y))
            .ToArray();
        var bytes = bits.Chunk(8).Where(eight => eight.Length == 8).Select(eight => (byte)Number(eight)).ToArray();
        Assert.Equal(QrCorrection.AllBytesIn(version), bytes.Length);

        return (TextIn(Untangle(bytes, version, level), version), version, level);
    }

    private static bool[,] Squares(Picture picture)
    {
        Assert.Equal(picture.Width, picture.Height);

        // The rings at the top left are seven squares wide, after the free space of four.
        var start = Enumerable.Range(0, picture.Width).First(at => IsDark(at, at));
        var square = start / 4;
        var size = (picture.Width / square) - 8;
        var squares = new bool[size, size];
        Assert.Equal(0, picture.Width % square);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                squares[x, y] = IsDark(start + (x * square) + (square / 2), start + (y * square) + (square / 2));
            }
        }

        return squares;

        bool IsDark(int x, int y) => picture.Pixels[((y * picture.Width) + x) * 4] == 0;
    }

    private static bool[,] Fixed(int version, int size)
    {
        var isFixed = new bool[size, size];
        Fill(0, 0, 9, 9);
        Fill(size - 8, 0, 8, 9);
        Fill(0, size - 8, 9, 8);
        Fill(6, 0, 1, size);
        Fill(0, 6, size, 1);

        if (version >= 7)
        {
            Fill(size - 11, 0, 3, 6);
            Fill(0, size - 11, 6, 3);
        }

        int[] places = version switch
        {
            1 => [],
            < 7 => [6, size - 7],
            7 => [6, 22, 38],
            10 => [6, 28, 50],
            14 => [6, 26, 46, 66],
            22 => [6, 26, 50, 74, 98],
            32 => [6, 34, 60, 86, 112, 138],
            36 => [6, 24, 50, 76, 102, 128, 154],
            40 => [6, 30, 58, 86, 114, 142, 170],
            _ => throw new NotSupportedException($"The table of the tests has no version {version}."),
        };

        foreach (var x in places)
        {
            foreach (var y in places)
            {
                if (!((x == 6 && y == 6) || (x == 6 && y == places[^1]) || (x == places[^1] && y == 6)))
                {
                    Fill(x - 2, y - 2, 5, 5);
                }
            }
        }

        return isFixed;

        void Fill(int left, int top, int width, int height)
        {
            for (var y = top; y < top + height; y++)
            {
                for (var x = left; x < left + width; x++)
                {
                    isFixed[x, y] = true;
                }
            }
        }
    }

    private static byte[] Untangle(byte[] bytes, int version, QrLevel level)
    {
        var (each, count) = QrCorrection.Of(version, level);
        var shorter = count - (bytes.Length % count);
        var length = (bytes.Length / count) - each;
        var blocks = Enumerable.Range(0, count).Select(_ => new List<byte>()).ToArray();
        var at = 0;

        for (var column = 0; column < length + 1 + each; column++)
        {
            for (var block = 0; block < count; block++)
            {
                if (column != length || block >= shorter)
                {
                    blocks[block].Add(bytes[at++]);
                }
            }
        }

        // An intact block is zero at every one of these places.
        foreach (var block in blocks)
        {
            byte place = 1;

            for (var step = 0; step < each; step++)
            {
                byte sum = 0;

                foreach (var part in block)
                {
                    sum = (byte)(QrCorrection.Multiply(sum, place) ^ part);
                }

                Assert.Equal(0, sum);
                place = QrCorrection.Multiply(place, 2);
            }
        }

        return [.. blocks.SelectMany(block => block.Take(block.Count - each))];
    }

    private static string TextIn(byte[] bytes, int version)
    {
        var bits = new Queue<bool>(bytes.SelectMany(part => Enumerable.Range(0, 8).Select(at => ((part >> (7 - at)) & 1) != 0)));
        var text = new StringBuilder();
        var step = version < 10 ? 0 : version < 27 ? 1 : 2;

        switch (Take(4))
        {
            case 1:
                for (var left = Take(10 + (step * 2)); left > 0; left -= 3)
                {
                    var digits = Math.Min(3, left);
                    text.Append(Take((digits * 3) + 1).ToString($"D{digits}"));
                }

                return text.ToString();
            case 2:
                for (var left = Take(9 + (step * 2)); left > 0; left -= 2)
                {
                    var value = Take(left > 1 ? 11 : 6);
                    text.Append(left > 1 ? $"{Capitals[value / 45]}{Capitals[value % 45]}" : $"{Capitals[value]}");
                }

                return text.ToString();
            case 4:
                var length = Take(step == 0 ? 8 : 16);
                return Encoding.UTF8.GetString([.. Enumerable.Range(0, length).Select(_ => (byte)Take(8))]);
            default:
                throw new InvalidDataException("This kind of text isn't known.");
        }

        int Take(int count) => Number([.. Enumerable.Range(0, count).Select(_ => bits.Dequeue())]);
    }

    private static int Number(bool[] bits) => bits.Aggregate(0, (value, bit) => (value << 1) | (bit ? 1 : 0));
}
