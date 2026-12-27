using System.Buffers;
using System.Globalization;
using System.Text;

namespace Kitbelt.Tools.Csv;

/// <summary>What is wrong with a table, in words that help to repair it.</summary>
internal sealed class CsvMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <param name="Cells">The values of one row, without the quotes around them.</param>
/// <param name="Position">Where the row starts in the text.</param>
internal sealed record CsvRow(IReadOnlyList<string> Cells, int Position);

/// <summary>Reads and writes tables as text, by https://www.rfc-editor.org/rfc/rfc4180.</summary>
internal static class CsvTable
{
    private const int RowsToCompare = 10;

    // When two of them fit equally well, the first one is it.
    private static readonly char[] Separators = ['\t', ';', ',', '|'];

    /// <summary>The character between the values. A comma for a table with only one column.</summary>
    public static char SeparatorOf(string text)
    {
        var (best, most) = (',', 1);

        foreach (var separator in Separators)
        {
            var rows = Rows(text, separator, isStrict: false).Take(RowsToCompare).ToList();

            // In the right one every row has the same number of values. In a wrong one, some only happen to be there.
            if (rows.Count > 0 && rows[0].Cells.Count > most && rows.All(row => row.Cells.Count == rows[0].Cells.Count))
            {
                (best, most) = (separator, rows[0].Cells.Count);
            }
        }

        return most > 1
            ? best
            : Separators.MaxBy(separator => (Rows(text, separator, isStrict: false).FirstOrDefault()?.Cells.Count, separator == ','));
    }

    /// <exception cref="CsvMistake">A quote is never closed.</exception>
    public static IReadOnlyList<CsvRow> Read(string text, char separator) => [.. Rows(text, separator, isStrict: true)];

    public static string Write(IEnumerable<IReadOnlyList<string>> rows, char separator)
    {
        var special = SearchValues.Create([separator, '"', '\r', '\n']);

        return string.Join('\n', rows.Select(row => string.Join(separator, row.Select(cell =>
            cell.AsSpan().ContainsAny(special) || cell.StartsWith(' ') || cell.EndsWith(' ') || (row.Count == 1 && cell.Length == 0)
                ? $"\"{cell.Replace("\"", "\"\"")}\""
                : cell))));
    }

    /// <summary>With columns that also line up as plain text.</summary>
    public static string WriteMarkdown(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        const int widest = 40;

        var cells = rows.Select(row => row.Select(cell => cell.Trim().Replace("|", @"\|").ReplaceLineEndings("<br>")).ToList()).ToList();
        var widths = Enumerable.Range(0, cells[0].Count).Select(at => Math.Clamp(cells.Max(row => row[at].Length), 3, widest)).ToList();
        var result = new StringBuilder();

        for (var i = 0; i < cells.Count; i++)
        {
            result.Append(i == 0 ? "" : "\n").Append('|');

            foreach (var (cell, width) in cells[i].Zip(widths))
            {
                result.Append(' ').Append(cell.PadRight(width)).Append(" |");
            }

            if (i == 0)
            {
                result.Append("\n|").AppendJoin('|', widths.Select(width => $" {new string('-', width)} ")).Append('|');
            }
        }

        return result.ToString();
    }

    private static IEnumerable<CsvRow> Rows(string text, char separator, bool isStrict)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        var (start, at) = (0, 0);

        while (at < text.Length)
        {
            if (text[at] == '"')
            {
                var quote = at++;

                while (true)
                {
                    var end = text.IndexOf('"', at);

                    if (end < 0)
                    {
                        if (isStrict)
                        {
                            throw new CsvMistake("This quote is never closed.", quote);
                        }

                        yield break;
                    }

                    cell.Append(text, at, end - at);
                    at = end + 1;

                    if (at == text.Length || text[at] != '"')
                    {
                        break;
                    }

                    // Two quotes inside a value stand for one.
                    cell.Append('"');
                    at++;
                }
            }

            // Also what stands behind a closed quote, so that nothing is lost.
            var next = text.AsSpan(at).IndexOfAny(separator, '\r', '\n');
            next = next < 0 ? text.Length : at + next;
            cell.Append(text, at, next - at);
            cells.Add(cell.ToString());
            cell.Clear();
            at = next;

            if (at < text.Length && text[at] == separator)
            {
                at++;

                if (at < text.Length)
                {
                    continue;
                }

                cells.Add("");
            }

            if (cells.Count > 1 || cells[0].Length > 0)
            {
                yield return new(cells, start);
            }

            cells = [];
            at += at + 1 < text.Length && text[at] == '\r' && text[at + 1] == '\n' ? 2 : 1;
            start = at;
        }
    }

    /// <summary>A name for every column, and none of them twice.</summary>
    public static IReadOnlyList<string> Names(CsvRow first)
    {
        var used = new HashSet<string>();

        return [.. first.Cells.Select((cell, at) =>
        {
            var name = string.IsNullOrWhiteSpace(cell) ? string.Create(CultureInfo.InvariantCulture, $"column {at + 1}") : cell.Trim();
            var (free, count) = (name, 2);

            while (!used.Add(free))
            {
                free = string.Create(CultureInfo.InvariantCulture, $"{name} {count++}");
            }

            return free;
        })];
    }
}
