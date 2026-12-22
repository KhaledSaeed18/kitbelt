using System.Globalization;
using System.Text;

namespace Kitbelt.Tools.Compare;

/// <param name="Added">How many lines, words or items are only in the second text.</param>
/// <param name="Removed">How many are only in the first.</param>
internal sealed record Report(string Text, int Added, int Removed)
{
    // Lines around a change, and letters around a changed word.
    private const int LinesAround = 3;
    private const int LettersAround = 60;

    // Marks below a very long line would be far out of sight.
    private const int LongLine = 1000;

    /// <summary>One line for each line of the texts, with - for the first text and + for the second.</summary>
    public static Report OfLines(string firstText, string secondText, Sameness sameness, bool everything)
    {
        var numbers = new Numbers(sameness);
        var first = Pieces.Lines(firstText, numbers);
        var second = Pieces.Lines(secondText, numbers);
        var changes = WithoutSpaces(Differences.Find(first.Numbers, second.Numbers), first, second, sameness);
        var width = Math.Max(first.Count, second.Count).ToString(CultureInfo.InvariantCulture).Length;
        var result = new StringBuilder();
        var pairs = new Pairs(sameness);
        var (added, removed) = (0, 0);
        var at = 0;

        void Write(Pieces text, int line, char sign)
        {
            result.Append((line + 1).ToString(CultureInfo.InvariantCulture).PadLeft(width))
                .Append(' ').Append(sign).Append(' ').Append(text.Line(line)).Append('\n');
        }

        void WriteMarks(string marks)
        {
            if (marks.Length > 0)
            {
                result.Append(' ', width + 3).Append(marks).Append('\n');
            }
        }

        void WriteSame(int end, bool isStart, bool isEnd)
        {
            var from = isStart ? at : Math.Min(end, at + LinesAround);
            var to = isEnd ? end : Math.Max(from, end - LinesAround);

            // Leaving out one line would save nothing.
            if (everything || to - from < 2)
            {
                from = to = end;
            }

            for (; at < from; at++)
            {
                Write(first, at, ' ');
            }

            if (to > from)
            {
                result.Append("… ").Append((to - from).ToString("N0", CultureInfo.InvariantCulture)).Append(" same lines\n");
                at = to;
            }

            for (; at < end; at++)
            {
                Write(first, at, ' ');
            }
        }

        foreach (var change in changes)
        {
            WriteSame(change.FirstStart, isStart: change == changes[0], isEnd: false);
            removed += change.FirstEnd - change.FirstStart;
            added += change.SecondEnd - change.SecondStart;

            var (a, b) = (change.FirstStart, change.SecondStart);

            foreach (var (pairA, pairB, marksA, marksB) in pairs.In(change, first, second))
            {
                for (; a < pairA; a++)
                {
                    Write(first, a, '-');
                }

                for (; b < pairB; b++)
                {
                    Write(second, b, '+');
                }

                Write(first, a++, '-');
                WriteMarks(marksA);
                Write(second, b++, '+');
                WriteMarks(marksB);
            }

            for (; a < change.FirstEnd; a++)
            {
                Write(first, a, '-');
            }

            for (; b < change.SecondEnd; b++)
            {
                Write(second, b, '+');
            }

            at = change.FirstEnd;
        }

        WriteSame(first.Count, isStart: false, isEnd: true);

        return new Report(changes.Count == 0 ? "" : result.ToString().TrimEnd('\n'), added, removed);
    }

    /// <summary>The text itself, with [-what is gone-] and {+what is new+}.</summary>
    public static Report OfWords(string firstText, string secondText, Sameness sameness, bool everything)
    {
        var numbers = new Numbers(sameness);
        var first = Pieces.Words(firstText, numbers);
        var second = Pieces.Words(secondText, numbers);
        var changes = Join(WithoutSpaces(Differences.Find(first.Numbers, second.Numbers), first, second, sameness), first);
        var result = new StringBuilder();
        var (added, removed) = (0, 0);
        var at = 0;

        void WriteSame(int end, bool isStart, bool isEnd)
        {
            var same = first.Between(at, end);
            var before = isStart ? 0 : LettersAround;
            var after = isEnd ? 0 : LettersAround;

            if (everything || same.Length <= before + after + 20)
            {
                result.Append(same);
                return;
            }

            // Not in the middle of an emoji.
            if (before > 0 && char.IsHighSurrogate(same[before - 1]))
            {
                before--;
            }

            if (after > 0 && char.IsLowSurrogate(same[^after]))
            {
                after--;
            }

            result.Append(same[..before]).Append(isStart ? "… " : isEnd ? " …" : " … ").Append(same[^after..]);
        }

        foreach (var change in changes)
        {
            WriteSame(change.FirstStart, isStart: change == changes[0], isEnd: false);

            if (change.FirstEnd > change.FirstStart)
            {
                result.Append("[-").Append(first.Between(change.FirstStart, change.FirstEnd)).Append("-]");
                removed += Words(first, change.FirstStart, change.FirstEnd);
            }

            if (change.SecondEnd > change.SecondStart)
            {
                result.Append("{+").Append(second.Between(change.SecondStart, change.SecondEnd)).Append("+}");
                added += Words(second, change.SecondStart, change.SecondEnd);
            }

            at = change.FirstEnd;
        }

        WriteSame(first.Count, isStart: false, isEnd: true);

        return new Report(changes.Count == 0 ? "" : result.ToString(), added, removed);
    }

    /// <summary>What is only in one list, wherever it stands and however often.</summary>
    public static Report OfLists(string firstText, string secondText, Sameness sameness, bool everything)
    {
        var first = Items(firstText, sameness);
        var second = Items(secondText, sameness);
        var parts = new List<string>();

        void Add(string name, IEnumerable<string> items)
        {
            var list = items.ToList();

            if (list.Count > 0)
            {
                parts.Add($"{name} ({list.Count.ToString("N0", CultureInfo.InvariantCulture)})\n{string.Join('\n', list)}");
            }
        }

        var onlyFirst = first.Where(item => !second.ContainsKey(item.Key)).Select(item => item.Value).ToList();
        var onlySecond = second.Where(item => !first.ContainsKey(item.Key)).Select(item => item.Value).ToList();

        if (onlyFirst.Count + onlySecond.Count > 0)
        {
            Add("Only in the first", onlyFirst);
            Add("Only in the second", onlySecond);

            if (everything)
            {
                Add("In both", first.Where(item => second.ContainsKey(item.Key)).Select(item => item.Value));
            }
        }

        return new Report(string.Join("\n\n", parts), onlySecond.Count, onlyFirst.Count);
    }

    private static OrderedDictionary<string, string> Items(string text, Sameness sameness)
    {
        var items = new OrderedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            items.TryAdd(sameness.Simplify(line), line);
        }

        return items;
    }

    /// <summary>When spaces don't count, neither do places where only spaces or empty lines differ.</summary>
    private static List<Change> WithoutSpaces(List<Change> changes, Pieces first, Pieces second, Sameness sameness) =>
        sameness.IgnoreSpaces
            ? changes.FindAll(change =>
                !first.Between(change.FirstStart, change.FirstEnd).IsWhiteSpace()
                || !second.Between(change.SecondStart, change.SecondEnd).IsWhiteSpace())
            : changes;

    /// <summary>Changed words with only a space between them read better as one change.</summary>
    private static List<Change> Join(List<Change> changes, Pieces first)
    {
        var joined = new List<Change>();

        foreach (var change in changes)
        {
            if (joined.Count > 0
                && joined[^1] is var last
                && change.FirstStart - last.FirstEnd == 1
                && change.SecondStart - last.SecondEnd == 1
                && last.FirstEnd > last.FirstStart && last.SecondEnd > last.SecondStart
                && change.FirstEnd > change.FirstStart && change.SecondEnd > change.SecondStart
                && first[last.FirstEnd] is " ")
            {
                joined[^1] = new Change(last.FirstStart, change.FirstEnd, last.SecondStart, change.SecondEnd);
            }
            else
            {
                joined.Add(change);
            }
        }

        return joined;
    }

    private static int Words(Pieces text, int start, int end)
    {
        var count = 0;

        for (var i = start; i < end; i++)
        {
            count += text[i].IsWhiteSpace() ? 0 : 1;
        }

        return count;
    }

    /// <summary>Finds which removed line became which new one, and what changed in it.</summary>
    private sealed class Pairs(Sameness sameness)
    {
        private const int LookAhead = 20;
        private const double Alike = 0.4;

        // How many letters to look at. Enough for every change people read, and little enough for texts that
        // share nothing.
        private int _left = 5_000_000;

        public IEnumerable<(int First, int Second, string FirstMarks, string SecondMarks)> In(Change change, Pieces first, Pieces second)
        {
            var next = change.SecondStart;

            for (var a = change.FirstStart; a < change.FirstEnd; a++)
            {
                for (var b = next; b < Math.Min(change.SecondEnd, next + LookAhead) && _left > 0; b++)
                {
                    if (Marks(first.Line(a), second.Line(b)) is { } marks)
                    {
                        yield return (a, b, marks.First, marks.Second);
                        next = b + 1;
                        break;
                    }
                }
            }
        }

        /// <returns>Null when the lines have too little in common to be the same line.</returns>
        private (string First, string Second)? Marks(ReadOnlySpan<char> firstLine, ReadOnlySpan<char> secondLine)
        {
            _left -= firstLine.Length + secondLine.Length;

            if (firstLine.Length > LongLine || secondLine.Length > LongLine)
            {
                return null;
            }

            var numbers = new Numbers(sameness);
            var first = Pieces.Words(firstLine.ToString(), numbers);
            var second = Pieces.Words(secondLine.ToString(), numbers);
            var changes = Differences.Find(first.Numbers, second.Numbers);
            var firstMarks = new StringBuilder();
            var secondMarks = new StringBuilder();
            var (same, all) = (0, Math.Max(Letters(firstLine), Letters(secondLine)));
            var (a, b) = (0, 0);

            foreach (var change in changes.Append(new Change(first.Count, first.Count, second.Count, second.Count)))
            {
                same += Letters(first.Between(a, change.FirstStart));
                Mark(firstMarks, first.Between(a, change.FirstStart), ' ');
                Mark(firstMarks, first.Between(change.FirstStart, change.FirstEnd), '^');
                Mark(secondMarks, second.Between(b, change.SecondStart), ' ');
                Mark(secondMarks, second.Between(change.SecondStart, change.SecondEnd), '^');
                (a, b) = (change.FirstEnd, change.SecondEnd);
            }

            return all == 0 || same < all * Alike
                ? null
                : (firstMarks.ToString().TrimEnd(), secondMarks.ToString().TrimEnd());
        }

        /// <summary>A tab stays one, so the marks are below the right letters.</summary>
        private static void Mark(StringBuilder marks, ReadOnlySpan<char> text, char sign)
        {
            foreach (var letter in text)
            {
                marks.Append(letter == '\t' && sign == ' ' ? '\t' : sign);
            }
        }

        private static int Letters(ReadOnlySpan<char> text)
        {
            var count = 0;

            foreach (var letter in text)
            {
                count += char.IsWhiteSpace(letter) ? 0 : 1;
            }

            return count;
        }
    }
}
