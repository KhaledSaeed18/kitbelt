namespace Kitbelt.Tools.Compare;

/// <summary>A place where two texts differ: what is only in the first, and what the second has instead.</summary>
internal readonly record struct Change(int FirstStart, int FirstEnd, int SecondStart, int SecondEnd);

/// <summary>
/// Finds what differs between two lists of numbers, each standing for a line or a word. It finds the shortest
/// answer, as Myers described it, unless the lists have so little in common that this would take too long.
/// </summary>
internal static class Differences
{
    private const int Unreachable = int.MinValue / 2;

    public static List<Change> Find(int[] first, int[] second)
    {
        var start = first.AsSpan().CommonPrefixLength(second);
        var end = 0;

        while (end < Math.Min(first.Length, second.Length) - start && first[^(end + 1)] == second[^(end + 1)])
        {
            end++;
        }

        var onlyFirst = new bool[first.Length];
        var onlySecond = new bool[second.Length];

        // What isn't in the other list at all needs no search.
        var a = Shared(first, second, start, end, onlyFirst);
        var b = Shared(second, first, start, end, onlySecond);

        Search(first, second, a, b, onlyFirst, onlySecond);

        return Slide(Collect(onlyFirst, onlySecond), first, second);
    }

    /// <summary>The places of what is in the other list too. The rest is marked.</summary>
    private static int[] Shared(int[] list, int[] other, int start, int end, bool[] marks)
    {
        var known = new HashSet<int>(other[start..(other.Length - end)]);
        var shared = new List<int>();

        for (var i = start; i < list.Length - end; i++)
        {
            if (known.Contains(list[i]))
            {
                shared.Add(i);
            }
            else
            {
                marks[i] = true;
            }
        }

        return [.. shared];
    }

    private static void Search(int[] first, int[] second, int[] a, int[] b, bool[] onlyFirst, bool[] onlySecond)
    {
        var (x0, y0) = (0, 0);
        var work = 0L;

        while (x0 < a.Length && y0 < b.Length)
        {
            var (n, m) = (a.Length - x0, b.Length - y0);

            // How many differences to look ahead. After much work a good answer has to do.
            var limit = Math.Min(n + m, work < 50_000_000 ? 4000 : work < 1_000_000_000 ? 256 : 32);
            var steps = new List<int[]>();
            var (endX, endK) = (0, 0);

            for (var d = 0; d <= limit; d++)
            {
                var before = d == 0 ? [] : steps[^1];
                var reached = new int[d + 1];
                var best = -1;
                steps.Add(reached);
                work += d + 1;

                for (var i = 0; i <= d; i++)
                {
                    var k = (2 * i) - d;
                    var x = d == 0 ? 0 : Step(before, d, i, n, m).X;
                    var from = x;

                    if (x >= 0)
                    {
                        while (x < n && x - k < m && first[a[x0 + x]] == second[b[y0 + x - k]])
                        {
                            x++;
                        }

                        work += x - from;

                        if ((2 * x) - k > best)
                        {
                            best = (2 * x) - k;
                            (endX, endK) = (x, k);
                        }
                    }

                    reached[i] = x;
                }

                if (best == n + m)
                {
                    break;
                }
            }

            // Back along the way, marking each step that isn't in both.
            var atX = endX;
            var atK = endK;

            for (var d = steps.Count - 1; d > 0; d--)
            {
                var (x, isSecond) = Step(steps[d - 1], d, (atK + d) / 2, n, m);

                if (isSecond)
                {
                    onlySecond[b[y0 + x - atK - 1]] = true;
                    atK++;
                    atX = x;
                }
                else
                {
                    onlyFirst[a[x0 + x - 1]] = true;
                    atK--;
                    atX = x - 1;
                }
            }

            x0 += endX;
            y0 += endX - endK;
        }

        for (; x0 < a.Length; x0++)
        {
            onlyFirst[a[x0]] = true;
        }

        for (; y0 < b.Length; y0++)
        {
            onlySecond[b[y0]] = true;
        }
    }

    /// <summary>The furthest place on a diagonal after one more difference, and in which list that one is.</summary>
    private static (int X, bool IsSecond) Step(int[] before, int d, int i, int n, int m)
    {
        var k = (2 * i) - d;
        var down = i < d ? before[i] : Unreachable;
        var right = i > 0 ? before[i - 1] + 1 : Unreachable;

        if (down < 0 || down - k > m)
        {
            down = Unreachable;
        }

        if (right < 0 || right > n)
        {
            right = Unreachable;
        }

        return right > down ? (right, false) : (down, true);
    }

    private static List<Change> Collect(bool[] onlyFirst, bool[] onlySecond)
    {
        var changes = new List<Change>();

        for (int i = 0, j = 0; i < onlyFirst.Length || j < onlySecond.Length; i++, j++)
        {
            var (startI, startJ) = (i, j);

            while (i < onlyFirst.Length && onlyFirst[i])
            {
                i++;
            }

            while (j < onlySecond.Length && onlySecond[j])
            {
                j++;
            }

            if (i > startI || j > startJ)
            {
                changes.Add(new Change(startI, i, startJ, j));
            }
        }

        return changes;
    }

    /// <summary>
    /// Moves what was only added or only removed as far down as it goes. A new function then starts with its
    /// name, and not with the bracket that ends the one before.
    /// </summary>
    private static List<Change> Slide(List<Change> changes, int[] first, int[] second)
    {
        var result = new List<Change>();

        for (var i = changes.Count - 1; i >= 0; i--)
        {
            var (a, aEnd, b, bEnd) = changes[i];
            var next = result.Count > 0 ? result[^1] : new Change(first.Length, first.Length, second.Length, second.Length);

            while ((a == aEnd || b == bEnd)
                && aEnd < next.FirstStart
                && bEnd < next.SecondStart
                && (a == aEnd ? second[b] == second[bEnd] : first[a] == first[aEnd]))
            {
                (a, aEnd, b, bEnd) = (a + 1, aEnd + 1, b + 1, bEnd + 1);
            }

            if (result.Count > 0 && aEnd == next.FirstStart && bEnd == next.SecondStart)
            {
                result[^1] = new Change(a, next.FirstEnd, b, next.SecondEnd);
            }
            else
            {
                result.Add(new Change(a, aEnd, b, bEnd));
            }
        }

        result.Reverse();
        return result;
    }
}
