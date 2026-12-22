using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.ScreenText;

/// <summary>Puts recognized words in the order in which people read them.</summary>
internal static class TextRows
{
    /// <summary>
    /// Windows makes several lines out of a row with gaps, and gives a table column by column. Here they
    /// are one row again, with a tab where the gap is as wide as between columns.
    /// </summary>
    public static IReadOnlyList<string> From(IReadOnlyList<ScreenLine> lines)
    {
        var rows = new List<Row>();

        foreach (var line in lines.Where(line => line.Words.Count > 0).OrderBy(line => MiddleOf(line.Words)))
        {
            // Only the last row can be meant, because the lines come from top to bottom.
            if (rows.Count > 0 && rows[^1] is var row && MiddleOf(line.Words) - row.Middle < Math.Min(row.Height, HeightOf(line.Words)) / 2)
            {
                row.Words.AddRange(line.Words);
            }
            else
            {
                rows.Add(new([.. line.Words], MiddleOf(line.Words), HeightOf(line.Words)));
            }
        }

        return [.. rows.Select(row => Write([.. row.Words.OrderBy(word => word.Area.Left)], row.Height))];
    }

    private static string Write(IReadOnlyList<ScreenWord> words, double height)
    {
        var text = new StringBuilder(words[0].Text);

        for (var at = 1; at < words.Count; at++)
        {
            var (before, word) = (words[at - 1], words[at]);
            var gap = word.Area.Left - before.Area.Right;

            if (gap > height * 1.5)
            {
                text.Append('\t');
            }
            else if (!IsWithoutSpaces(before.Text[^1]) || !IsWithoutSpaces(word.Text[0]))
            {
                text.Append(' ');
            }

            text.Append(word.Text);
        }

        return text.ToString();
    }

    /// <summary>Chinese and Japanese have no spaces, but Windows makes a word of each sign.</summary>
    private static bool IsWithoutSpaces(char letter) =>
        letter is (>= '\u3000' and <= '\u30FF') or (>= '\u3400' and <= '\u9FFF') or (>= '\uF900' and <= '\uFAFF') or (>= '\uFF00' and <= '\uFFEF');

    private static double MiddleOf(IReadOnlyList<ScreenWord> words) =>
        (words.Min(word => word.Area.Top) + words.Max(word => word.Area.Bottom)) / 2.0;

    private static double HeightOf(IReadOnlyList<ScreenWord> words) =>
        words.Max(word => word.Area.Bottom) - words.Min(word => word.Area.Top);

    private sealed record Row(List<ScreenWord> Words, double Middle, double Height);
}
