using System.Globalization;
using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>Writes a list with one line for each row, so other programs can look through it.</summary>
internal static class Rows
{
    // One program with dozens of ports would push everything else out of sight.
    private const int WidestColumn = 28;

    /// <param name="width">How many letters fit in a line of the terminal, or null when it doesn't matter.</param>
    public static string Write(IReadOnlyList<ListSection> sections, int? width)
    {
        var rows = sections.SelectMany(section => section.Rows).ToArray();
        var marks = Widest(rows, row => row.Mark);
        var names = Widest(rows, row => row.Name);
        var numbers = Widest(rows, NumberOf);
        var values = Widest(rows, row => row.Value);
        var result = new StringBuilder();

        foreach (var section in sections)
        {
            result.Append(result.Length == 0 ? "" : "\n");
            Append(section.Note is null ? section.Name : $"{section.Name}  {section.Note}");

            foreach (var row in section.Rows)
            {
                Append(
                    "  "
                    + Left(row.Mark, marks)
                    + Left(row.Name, names)
                    + Right(NumberOf(row), numbers)
                    + Right(row.Value, values)
                    + row.Detail);
            }
        }

        return result.ToString();

        void Append(string line) => result.Append(Cut(OnOneLine(line), width)).Append('\n');
    }

    /// <summary>The number of a process, which other commands ask for.</summary>
    private static string? NumberOf(ListRow row) => row.ExactNumber?.ToString(CultureInfo.InvariantCulture);

    private static int Widest(ListRow[] rows, Func<ListRow, string?> column) =>
        Math.Min(WidestColumn, rows.Select(row => column(row)?.Length ?? 0).DefaultIfEmpty().Max());

    private static string Left(string? text, int width) => width == 0 ? "" : (text ?? "").PadRight(width) + "  ";

    private static string Right(string? text, int width) => width == 0 ? "" : (text ?? "").PadLeft(width) + "  ";

    /// <summary>Names and commands come from other programs, and could hold anything.</summary>
    private static string OnOneLine(string line) =>
        string.Create(line.Length, line, (letters, from) =>
        {
            for (var at = 0; at < letters.Length; at++)
            {
                letters[at] = char.IsControl(from[at]) ? ' ' : from[at];
            }
        }).TrimEnd();

    private static string Cut(string line, int? width)
    {
        if (width is not { } most || line.Length < most || most < 20)
        {
            return line;
        }

        // The last column stays empty, or some terminals add an empty line. Half an emoji shows as an error.
        var end = most - 2;
        return line[..(char.IsHighSurrogate(line[end - 1]) ? end - 1 : end)] + "…";
    }
}
