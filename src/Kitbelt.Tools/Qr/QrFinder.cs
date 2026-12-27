namespace Kitbelt.Tools.Qr;

/// <summary>Finds QR codes in a picture, also ones that are turned, seen from the side, or light on dark.</summary>
internal static class QrFinder
{
    private const int MostCorners = 24;
    private const int MostTries = 60;

    /// <param name="pixels">Line after line, with four bytes for each: blue, green, red and one that isn't used.</param>
    /// <returns>What is in them, each text once.</returns>
    public static IReadOnlyList<string> Read(byte[] pixels, int width, int height)
    {
        var light = new byte[width * height];

        for (var at = 0; at < light.Length; at++)
        {
            light[at] = (byte)(((pixels[at * 4] * 29) + (pixels[(at * 4) + 1] * 150) + (pixels[(at * 4) + 2] * 77)) >> 8);
        }

        // Most pictures on a screen are clean. The second way is for photos with shadows.
        foreach (var isDark in new Func<bool[]>[] { () => ByMiddle(light), () => ByPlace(light, width, height) })
        {
            var squares = new Bitmap(isDark(), width, height);

            foreach (var picture in new[] { squares, squares.Turned() })
            {
                var found = Find(picture);

                if (found.Count > 0)
                {
                    return found;
                }
            }
        }

        return [];
    }

    /// <summary>One border for all of it, where light and dark are the furthest apart (Otsu).</summary>
    private static bool[] ByMiddle(byte[] light)
    {
        var counts = new long[256];

        foreach (var value in light)
        {
            counts[value]++;
        }

        var all = counts.Select((count, value) => count * value).Sum();
        var (below, sum, best, border) = (0L, 0L, -1.0, 128);

        for (var value = 0; value < 255; value++)
        {
            below += counts[value];
            sum += counts[value] * value;
            var above = light.Length - below;

            if (below == 0 || above == 0)
            {
                continue;
            }

            var apart = ((double)sum / below) - ((double)(all - sum) / above);
            var score = apart * apart * below * above;

            if (score > best)
            {
                (best, border) = (score, value);
            }
        }

        return Array.ConvertAll(light, value => value <= border);
    }

    /// <summary>Each pixel is compared with what is around it.</summary>
    private static bool[] ByPlace(byte[] light, int width, int height)
    {
        var sums = new long[(width + 1) * (height + 1)];

        for (var y = 0; y < height; y++)
        {
            var row = 0L;

            for (var x = 0; x < width; x++)
            {
                row += light[(y * width) + x];
                sums[((y + 1) * (width + 1)) + x + 1] = sums[(y * (width + 1)) + x + 1] + row;
            }
        }

        var reach = Math.Max(12, Math.Min(width, height) / 12);
        var isDark = new bool[light.Length];

        for (var y = 0; y < height; y++)
        {
            var (top, bottom) = (Math.Max(0, y - reach), Math.Min(height, y + reach + 1));

            for (var x = 0; x < width; x++)
            {
                var (left, right) = (Math.Max(0, x - reach), Math.Min(width, x + reach + 1));
                var sum = sums[(bottom * (width + 1)) + right] - sums[(top * (width + 1)) + right] - sums[(bottom * (width + 1)) + left] + sums[(top * (width + 1)) + left];
                isDark[(y * width) + x] = (light[(y * width) + x] + 5L) * (bottom - top) * (right - left) < sum;
            }
        }

        return isDark;
    }

    private static List<string> Find(Bitmap picture)
    {
        var texts = new List<string>();
        var used = new HashSet<Corner>();
        var tries = 0;

        foreach (var three in Threes(Corners(picture)))
        {
            if (three.Any(used.Contains))
            {
                continue;
            }

            if (++tries > MostTries)
            {
                break;
            }

            if (Read(picture, three[0], three[1], three[2]) is { } text)
            {
                used.UnionWith(three);

                if (!texts.Contains(text))
                {
                    texts.Add(text);
                }
            }
        }

        return texts;
    }

    /// <summary>The rings in three corners of a code: dark, light, three times dark, light, dark, along any line through them.</summary>
    private static List<Corner> Corners(Bitmap picture)
    {
        var found = new List<Corner>();
        var runs = new int[5];

        for (var y = 0; y < picture.Height; y++)
        {
            Array.Clear(runs);
            var (count, isDark) = (0, false);

            for (var x = 0; x <= picture.Width; x++)
            {
                var now = x < picture.Width && picture[x, y];

                if (now == isDark && x < picture.Width)
                {
                    runs[4]++;
                    continue;
                }

                // A dark run has just ended.
                if (isDark && count >= 5 && AreRings(runs))
                {
                    Check(x - runs[4] - runs[3] - (runs[2] / 2.0), y, runs.Sum() / 7.0);
                }

                runs.AsSpan(1).CopyTo(runs);
                runs[4] = 1;
                count++;
                isDark = now;
            }
        }

        return [.. found.OrderByDescending(corner => corner.Seen).Take(MostCorners)];

        void Check(double x, int y, double square)
        {
            if (Middle(picture, x, y, 0, 1, square) is not { } down || Middle(picture, x, down.Place, 1, 0, square) is not { } across)
            {
                return;
            }

            var size = (down.Square + across.Square) / 2;
            var same = found.Find(corner => Math.Abs(corner.X - across.Place) < size * 2 && Math.Abs(corner.Y - down.Place) < size * 2);

            if (same is null)
            {
                found.Add(new(across.Place, down.Place, size));
            }
            else
            {
                same.Add(across.Place, down.Place, size);
            }
        }
    }

    private static bool AreRings(int[] runs)
    {
        var square = runs.Sum() / 7.0;
        var most = square * 0.7;
        return square >= 1
            && Math.Abs(runs[0] - square) < most && Math.Abs(runs[1] - square) < most && Math.Abs(runs[2] - (3 * square)) < 3 * most
            && Math.Abs(runs[3] - square) < most && Math.Abs(runs[4] - square) < most;
    }

    /// <summary>The middle of the rings along one direction, or null when there are none.</summary>
    private static (double Place, double Square)? Middle(Bitmap picture, double fromX, double fromY, int stepX, int stepY, double square)
    {
        var (x, y) = ((int)fromX, (int)fromY);

        if (!picture[x, y])
        {
            return null;
        }

        var runs = new int[5];
        var most = (int)(square * 6) + 3;
        var back = Walk(-1, 2);
        var ahead = Walk(1, 2);
        runs[2] = back + ahead + 1;

        if (!AreRings(runs))
        {
            return null;
        }

        var start = stepX == 1 ? x : y;
        return (start - back + (runs[2] / 2.0), runs.Sum() / 7.0);

        // Returns how much of the dark middle is on this side.
        int Walk(int way, int at)
        {
            var (middle, isDark) = (0, true);

            for (var step = 1; step <= most; step++)
            {
                var (nextX, nextY) = (x + (stepX * step * way), y + (stepY * step * way));
                var isInside = nextX >= 0 && nextY >= 0 && nextX < picture.Width && nextY < picture.Height;

                if (!isInside || picture[nextX, nextY] != isDark)
                {
                    at += way;
                    isDark = !isDark;

                    if (!isInside || at is < 0 or > 4)
                    {
                        break;
                    }
                }

                if (at == 2)
                {
                    middle++;
                }
                else
                {
                    runs[at]++;
                }
            }

            return middle;
        }
    }

    /// <summary>Three that could belong together, the best first: top left, top right and bottom left.</summary>
    private static IEnumerable<Corner[]> Threes(List<Corner> corners)
    {
        var threes = new List<(double Off, Corner[] Three)>();

        for (var a = 0; a < corners.Count; a++)
        {
            for (var b = a + 1; b < corners.Count; b++)
            {
                for (var c = b + 1; c < corners.Count; c++)
                {
                    Corner[] three = [corners[a], corners[b], corners[c]];
                    var squares = three.Select(corner => corner.Square).ToArray();

                    if (squares.Max() > squares.Min() * 1.7)
                    {
                        continue;
                    }

                    // The one across from the longest side is the top left.
                    var first = three.MaxBy(corner => Distance([.. three.Where(other => other != corner)]))!;
                    var others = three.Where(corner => corner != first).ToArray();
                    var (one, two, longest) = (Distance([first, others[0]]), Distance([first, others[1]]), Distance(others));

                    // A code is at least 21 squares wide, so its rings are at least 14 apart.
                    if (Math.Min(one, two) < 10 * squares.Average())
                    {
                        continue;
                    }

                    var off = (Math.Abs(one - two) / Math.Max(one, two)) + Math.Abs(1 - (Math.Sqrt((one * one) + (two * two)) / longest));

                    if (off > 0.6)
                    {
                        continue;
                    }

                    var isClockwise = ((others[0].X - first.X) * (others[1].Y - first.Y)) - ((others[0].Y - first.Y) * (others[1].X - first.X)) > 0;
                    threes.Add((off, isClockwise ? [first, others[0], others[1]] : [first, others[1], others[0]]));
                }
            }
        }

        return threes.OrderBy(three => three.Off).Select(three => three.Three);

        static double Distance(Corner[] two) => Math.Sqrt(Math.Pow(two[0].X - two[1].X, 2) + Math.Pow(two[0].Y - two[1].Y, 2));
    }

    private static string? Read(Bitmap picture, Corner topLeft, Corner topRight, Corner bottomLeft)
    {
        var across = Math.Sqrt(Math.Pow(topRight.X - topLeft.X, 2) + Math.Pow(topRight.Y - topLeft.Y, 2));
        var down = Math.Sqrt(Math.Pow(bottomLeft.X - topLeft.X, 2) + Math.Pow(bottomLeft.Y - topLeft.Y, 2));

        // Along a line that isn't straight in the picture, the rings look wider than they are.
        var angle = Math.Atan2(topRight.Y - topLeft.Y, topRight.X - topLeft.X);
        var stretch = Math.Max(Math.Abs(Math.Cos(angle)), Math.Abs(Math.Sin(angle)));
        var square = (topLeft.Square + topRight.Square + bottomLeft.Square) / 3 * stretch;
        var guess = ((across + down) / 2 / square) + 7;
        var version = (int)Math.Round((guess - 17) / 4);

        // The larger the code, the less sure is the guess.
        foreach (var other in new[] { 0, 1, -1, 2, -2, 3, -3 }.Select(step => version + step).Where(other => other is >= 1 and <= QrCode.LargestVersion))
        {
            var size = (other * 4) + 17;

            foreach (var map in Maps(picture, size, topLeft, topRight, bottomLeft))
            {
                var isDark = new bool[size, size];

                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var (pictureX, pictureY) = map.Place(x + 0.5, y + 0.5);
                        isDark[x, y] = picture[(int)Math.Floor(pictureX), (int)Math.Floor(pictureY)];
                    }
                }

                // The dotted lines tell a wrong size at once.
                if (DottedLines(isDark, size) && QrContent.Read(isDark) is { Length: > 0 } text)
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static bool DottedLines(bool[,] isDark, int size)
    {
        var right = 0;

        for (var at = 8; at < size - 8; at++)
        {
            right += (isDark[at, 6] == (at % 2 == 0) ? 1 : 0) + (isDark[6, at] == (at % 2 == 0) ? 1 : 0);
        }

        return right >= (size - 16) * 2 * 0.75;
    }

    /// <summary>Where the squares are in the picture. The small rings at the bottom right say how it is seen from the side.</summary>
    private static IEnumerable<Map> Maps(Bitmap picture, int size, Corner topLeft, Corner topRight, Corner bottomLeft)
    {
        var far = size - 3.5;
        var (x, y) = (topRight.X + bottomLeft.X - topLeft.X, topRight.Y + bottomLeft.Y - topLeft.Y);
        var flat = new Map(size, topLeft, topRight, bottomLeft, far, x, y);

        if (size > 21)
        {
            var small = size - 6.5;
            var (guessX, guessY) = flat.Place(small, small);

            if (SmallRings(picture, flat, small, guessX, guessY) is var (foundX, foundY))
            {
                yield return new Map(size, topLeft, topRight, bottomLeft, small, foundX, foundY);
            }
        }

        yield return flat;
    }

    private static (double X, double Y)? SmallRings(Bitmap picture, Map flat, double small, double guessX, double guessY)
    {
        // One step to the right and one down, in the picture.
        var (rightX, rightY) = flat.Place(small + 1, small);
        var (downX, downY) = flat.Place(small, small + 1);
        var (stepX, stepY) = ((X: rightX - guessX, Y: rightY - guessY), (X: downX - guessX, Y: downY - guessY));
        var reach = Math.Max(4, (int)(Math.Max(Math.Abs(stepX.X) + Math.Abs(stepX.Y), Math.Abs(stepY.X) + Math.Abs(stepY.Y)) * 5));
        var (best, count, sumX, sumY) = (21, 0, 0.0, 0.0);

        for (var offY = -reach; offY <= reach; offY++)
        {
            for (var offX = -reach; offX <= reach; offX++)
            {
                var (x, y) = (guessX + offX, guessY + offY);
                var right = 0;

                for (var down = -2; down <= 2 && right >= (down + 2) * 5 - 4; down++)
                {
                    for (var across = -2; across <= 2; across++)
                    {
                        var isDark = picture[(int)Math.Floor(x + (across * stepX.X) + (down * stepY.X)), (int)Math.Floor(y + (across * stepX.Y) + (down * stepY.Y))];
                        right += isDark == (Math.Max(Math.Abs(across), Math.Abs(down)) != 1) ? 1 : 0;
                    }
                }

                if (right > best)
                {
                    (best, count, sumX, sumY) = (right, 0, 0, 0);
                }

                if (right == best)
                {
                    count++;
                    sumX += x;
                    sumY += y;
                }
            }
        }

        return count == 0 ? null : (sumX / count, sumY / count);
    }

    private sealed class Corner(double x, double y, double square)
    {
        public double X { get; private set; } = x;

        public double Y { get; private set; } = y;

        /// <summary>How wide one square is there.</summary>
        public double Square { get; private set; } = square;

        public int Seen { get; private set; } = 1;

        public void Add(double x, double y, double square)
        {
            X = ((X * Seen) + x) / (Seen + 1);
            Y = ((Y * Seen) + y) / (Seen + 1);
            Square = ((Square * Seen) + square) / (Seen + 1);
            Seen++;
        }
    }

    /// <summary>What is outside counts as light.</summary>
    private sealed class Bitmap(bool[] isDark, int width, int height)
    {
        public int Width => width;

        public int Height => height;

        public bool this[int x, int y] => x >= 0 && y >= 0 && x < width && y < height && isDark[(y * width) + x];

        public Bitmap Turned() => new(Array.ConvertAll(isDark, one => !one), width, height);
    }

    /// <summary>Turns a place in the code into one in the picture, with four places that are known in both.</summary>
    private sealed class Map
    {
        private readonly double[] _factors;

        /// <param name="fourth">Where the fourth place is in the code, the same across and down.</param>
        public Map(int size, Corner topLeft, Corner topRight, Corner bottomLeft, double fourth, double x, double y)
        {
            const double near = 3.5;
            var far = size - near;
            _factors = Solve(
            [
                (near, near, topLeft.X, topLeft.Y), (far, near, topRight.X, topRight.Y), (near, far, bottomLeft.X, bottomLeft.Y), (fourth, fourth, x, y),
            ]);
        }

        public (double X, double Y) Place(double x, double y)
        {
            var below = (_factors[6] * x) + (_factors[7] * y) + 1;
            return (((_factors[0] * x) + (_factors[1] * y) + _factors[2]) / below, ((_factors[3] * x) + (_factors[4] * y) + _factors[5]) / below);
        }

        /// <summary>Eight equations with eight unknowns.</summary>
        private static double[] Solve((double X, double Y, double ToX, double ToY)[] places)
        {
            var rows = places.SelectMany(place => new double[][]
            {
                [place.X, place.Y, 1, 0, 0, 0, -place.X * place.ToX, -place.Y * place.ToX, place.ToX],
                [0, 0, 0, place.X, place.Y, 1, -place.X * place.ToY, -place.Y * place.ToY, place.ToY],
            }).ToArray();

            for (var column = 0; column < 8; column++)
            {
                var largest = Enumerable.Range(column, 8 - column).MaxBy(row => Math.Abs(rows[row][column]));
                (rows[column], rows[largest]) = (rows[largest], rows[column]);

                for (var row = 0; row < 8; row++)
                {
                    if (row == column || rows[column][column] == 0)
                    {
                        continue;
                    }

                    var factor = rows[row][column] / rows[column][column];

                    for (var at = column; at < 9; at++)
                    {
                        rows[row][at] -= factor * rows[column][at];
                    }
                }
            }

            return [.. rows.Select((row, at) => row[at] == 0 ? 0 : row[8] / row[at])];
        }
    }
}
