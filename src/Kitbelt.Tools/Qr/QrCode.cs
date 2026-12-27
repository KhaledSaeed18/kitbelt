namespace Kitbelt.Tools.Qr;

/// <summary>A QR code as ISO/IEC 18004 describes it: which of its squares are dark.</summary>
internal sealed class QrCode
{
    public const int LargestVersion = 40;

    private readonly bool[,] _isDark;

    // The squares that are the same whatever the text is.
    private readonly bool[,] _isFixed;

    private QrCode(int version, QrLevel level)
    {
        Version = version;
        Level = level;
        Size = (version * 4) + 17;
        _isDark = new bool[Size, Size];
        _isFixed = new bool[Size, Size];

        DrawFixed();
    }

    private QrCode(int version, QrLevel level, byte[] bytes)
        : this(version, level)
    {
        DrawBytes(bytes);

        // Of eight patterns laid over it, the one that makes it easiest to read.
        var best = Enumerable.Range(0, 8).MinBy(mask =>
        {
            Lay(mask);
            DrawFormat(mask);
            var penalty = Penalty();
            Lay(mask);
            return penalty;
        });

        Lay(best);
        DrawFormat(best);
        Mask = best;
    }

    /// <summary>1 to 40. Each one is four squares larger than the one before.</summary>
    public int Version { get; }

    public QrLevel Level { get; }

    public int Mask { get; }

    /// <summary>How many squares it is wide and high, without the free space around it.</summary>
    public int Size { get; }

    public bool this[int x, int y] => _isDark[x, y];

    /// <returns>Null when the text is too long.</returns>
    public static QrCode? Of(string text, QrLevel level)
    {
        var content = new QrText(text);

        for (var version = 1; version <= LargestVersion; version++)
        {
            var room = QrCorrection.RoomIn(version, level);

            if (content.BitsIn(version) <= room * 8)
            {
                return new(version, level, QrCorrection.Add(content.Write(version, room), version, level));
            }
        }

        return null;
    }

    /// <summary>The squares that hold no text.</summary>
    public static bool[,] FixedIn(int version) => new QrCode(version, QrLevel.Low)._isFixed;

    /// <summary>The level and the mask with the bits that repair them, as they are drawn.</summary>
    /// <param name="value">Two bits for the level, and three for the mask.</param>
    public static int FormatBits(int value) => ((value << 10) | Rest(value, 10, 0x537)) ^ 0x5412;

    private void Fix(int x, int y, bool isDark)
    {
        if (x >= 0 && y >= 0 && x < Size && y < Size)
        {
            _isDark[x, y] = isDark;
            _isFixed[x, y] = true;
        }
    }

    private void DrawFixed()
    {
        for (var at = 0; at < Size; at++)
        {
            Fix(6, at, at % 2 == 0);
            Fix(at, 6, at % 2 == 0);
        }

        // The rings in three corners, with a light line around them.
        foreach (var (left, top) in new[] { (3, 3), (Size - 4, 3), (3, Size - 4) })
        {
            DrawRings(left, top, 4);
        }

        var places = SmallPlaces();

        for (var across = 0; across < places.Length; across++)
        {
            for (var down = 0; down < places.Length; down++)
            {
                var isCorner = (across, down) == (0, 0) || (across, down) == (0, places.Length - 1) || (across, down) == (places.Length - 1, 0);

                if (!isCorner)
                {
                    DrawRings(places[across], places[down], 2);
                }
            }
        }

        // Their places are taken now, and the right values come with the mask.
        DrawFormat(0);
        DrawVersion();
    }

    private void DrawRings(int x, int y, int radius)
    {
        for (var down = -radius; down <= radius; down++)
        {
            for (var across = -radius; across <= radius; across++)
            {
                var ring = Math.Max(Math.Abs(down), Math.Abs(across));
                Fix(x + across, y + down, radius == 4 ? ring is not (2 or 4) : ring != 1);
            }
        }
    }

    private int[] SmallPlaces()
    {
        if (Version == 1)
        {
            return [];
        }

        var count = (Version / 7) + 2;
        var step = Version == 32 ? 26 : (int)Math.Ceiling((Size - 13) / ((count * 2) - 2.0)) * 2;
        return [6, .. Enumerable.Range(0, count - 1).Select(at => Size - 7 - ((count - 2 - at) * step))];
    }

    /// <summary>The level and the mask, twice, with bits that repair them.</summary>
    private void DrawFormat(int mask)
    {
        var level = Level switch { QrLevel.Low => 1, QrLevel.Medium => 0, QrLevel.Quartile => 3, _ => 2 };
        var bits = FormatBits((level << 3) | mask);

        for (var at = 0; at < 15; at++)
        {
            var isDark = ((bits >> at) & 1) != 0;

            // Around the rings at the top left.
            var (x, y) = at switch
            {
                < 6 => (8, at),
                < 8 => (8, at + 1),
                8 => (7, 8),
                _ => (14 - at, 8),
            };
            Fix(x, y, isDark);

            // And next to the other two.
            Fix(at < 8 ? Size - 1 - at : 8, at < 8 ? 8 : Size - 15 + at, isDark);
        }

        Fix(8, Size - 8, true);
    }

    private void DrawVersion()
    {
        if (Version < 7)
        {
            return;
        }

        var bits = (Version << 12) | Rest(Version, 12, 0x1F25);

        for (var at = 0; at < 18; at++)
        {
            var isDark = ((bits >> at) & 1) != 0;
            Fix(Size - 11 + (at % 3), at / 3, isDark);
            Fix(at / 3, Size - 11 + (at % 3), isDark);
        }
    }

    private static int Rest(int value, int count, int divisor)
    {
        var rest = value;

        for (var step = 0; step < count; step++)
        {
            rest = (rest << 1) ^ ((rest >> (count - 1)) * divisor);
        }

        return rest;
    }

    /// <summary>In a snake of two squares, from the bottom right up and down to the left.</summary>
    private void DrawBytes(byte[] bytes)
    {
        var at = 0;

        foreach (var (x, y) in Snake(Size).Where(place => !_isFixed[place.X, place.Y]))
        {
            // The last few squares have no bit and stay light.
            _isDark[x, y] = at < bytes.Length * 8 && ((bytes[at / 8] >> (7 - (at % 8))) & 1) != 0;
            at++;
        }
    }

    internal static IEnumerable<(int X, int Y)> Snake(int size)
    {
        var isUp = true;

        for (var right = size - 1; right >= 1; right -= 2)
        {
            // The dotted line takes a whole column.
            if (right == 6)
            {
                right--;
            }

            for (var step = 0; step < size; step++)
            {
                var y = isUp ? size - 1 - step : step;
                yield return (right, y);
                yield return (right - 1, y);
            }

            isUp = !isUp;
        }
    }

    internal static bool IsTurned(int mask, int x, int y) => mask switch
    {
        0 => (x + y) % 2 == 0,
        1 => y % 2 == 0,
        2 => x % 3 == 0,
        3 => (x + y) % 3 == 0,
        4 => ((x / 3) + (y / 2)) % 2 == 0,
        5 => (x * y % 2) + (x * y % 3) == 0,
        6 => ((x * y % 2) + (x * y % 3)) % 2 == 0,
        _ => (((x + y) % 2) + (x * y % 3)) % 2 == 0,
    };

    /// <summary>Done twice, everything is as before.</summary>
    private void Lay(int mask)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                _isDark[x, y] ^= !_isFixed[x, y] && IsTurned(mask, x, y);
            }
        }
    }

    /// <summary>How hard it is to read, by the four rules of the standard.</summary>
    private int Penalty()
    {
        var penalty = 0;
        var dark = 0;

        for (var line = 0; line < Size; line++)
        {
            var row = line;
            penalty += PenaltyOf(at => _isDark[at, row]) + PenaltyOf(at => _isDark[row, at]);
        }

        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                dark += _isDark[x, y] ? 1 : 0;

                if (x > 0 && y > 0 && _isDark[x, y] == _isDark[x - 1, y] && _isDark[x, y] == _isDark[x, y - 1]
                    && _isDark[x, y] == _isDark[x - 1, y - 1])
                {
                    penalty += 3;
                }
            }
        }

        // Ten for every five percent away from half dark.
        return penalty + (Math.Abs((dark * 20) - (Size * Size * 10)) / (Size * Size) * 10);
    }

    /// <summary>Long runs of one color, and what looks like the rings in the corners.</summary>
    private int PenaltyOf(Func<int, bool> isDark)
    {
        const int rings = 0b1011101;
        var (penalty, run, last) = (0, 0, 0);

        for (var at = 0; at < Size; at++)
        {
            run = at > 0 && isDark(at) == isDark(at - 1) ? run + 1 : 1;
            penalty += run == 5 ? 3 : run > 5 ? 1 : 0;
            last = ((last << 1) | (isDark(at) ? 1 : 0)) & 0x7FF;

            // With four light squares on one side.
            if (at >= 10 && (last == rings << 4 || last == rings))
            {
                penalty += 40;
            }
        }

        return penalty;
    }
}
