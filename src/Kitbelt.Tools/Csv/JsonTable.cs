using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Yaml;

namespace Kitbelt.Tools.Csv;

/// <summary>Turns JSON into rows, and rows into JSON.</summary>
internal static partial class JsonTable
{
    // Programs round a longer number, and it is an id or a phone number then anyway.
    private const int MostDigits = 15;

    /// <returns>The rows, with the names of the columns first. Null when the JSON isn't a table.</returns>
    public static IReadOnlyList<IReadOnlyList<string>>? ToRows(JsonItem root)
    {
        var items = root.Kind == JsonKind.Array ? [.. root.Entries.Select(entry => entry.Value)] : new List<JsonItem> { root };

        if (items.Count == 0)
        {
            return null;
        }

        if (items.All(item => item.Kind == JsonKind.Array))
        {
            var width = items.Max(item => item.Entries.Count);
            return width == 0 ? null : [.. items.Select(item => (IReadOnlyList<string>)
                [.. Enumerable.Range(0, width).Select(at => at < item.Entries.Count ? Cell(item.Entries[at].Value) : "")])];
        }

        if (items.All(item => !item.IsContainer))
        {
            return root.Kind == JsonKind.Array ? [["value"], .. items.Select(item => (IReadOnlyList<string>)[Cell(item)])] : null;
        }

        if (items.Any(item => item.Kind != JsonKind.Object))
        {
            return null;
        }

        // A column stands where its name is first seen, also when only a later row has it.
        var columns = new Dictionary<string, int>();
        var rows = items.Select(item =>
        {
            var row = new Dictionary<int, string>();
            Add(item, "", row);
            return row;
        }).ToList();

        return columns.Count == 0 ? null
            : [[.. columns.Keys], .. rows.Select(row => (IReadOnlyList<string>)
                [.. Enumerable.Range(0, columns.Count).Select(at => row.GetValueOrDefault(at, ""))])];

        void Add(JsonItem item, string before, Dictionary<int, string> row)
        {
            foreach (var entry in item.Entries)
            {
                var name = before + entry.Name;

                if (entry.Value is { Kind: JsonKind.Object, Entries.Count: > 0 })
                {
                    Add(entry.Value, name + ".", row);
                    continue;
                }

                if (!columns.TryGetValue(name, out var column))
                {
                    columns.Add(name, column = columns.Count);
                }

                row[column] = Cell(entry.Value);
            }
        }
    }

    /// <exception cref="CsvMistake">A row has more values than there are columns.</exception>
    public static JsonItem ToJson(IReadOnlyList<CsvRow> rows, bool onlyText)
    {
        var names = CsvTable.Names(rows[0]);

        return new(JsonKind.Array)
        {
            Entries = [.. Even(rows).Skip(1).Select(row => new JsonEntry(null, null, new(JsonKind.Object)
            {
                Entries = [.. names.Zip(row, (name, cell) => new JsonEntry(YamlScalar.Escape(name), name, Value(cell, onlyText)))],
            }))],
        };
    }

    /// <summary>The same number of values in every row.</summary>
    /// <exception cref="CsvMistake">A row has more values than there are columns.</exception>
    public static IEnumerable<IReadOnlyList<string>> Even(IReadOnlyList<CsvRow> rows)
    {
        var width = rows[0].Cells.Count;

        return rows.Select(row =>
            row.Cells.Skip(width).Any(cell => cell.Length > 0)
                ? throw new CsvMistake($"This row has {row.Cells.Count} values, but the first one has {width}.", row.Position)
                : (IReadOnlyList<string>)[.. row.Cells.Take(width), .. Enumerable.Repeat("", Math.Max(0, width - row.Cells.Count))]);
    }

    private static string Cell(JsonItem item) => item.Kind switch
    {
        JsonKind.Null => "",
        JsonKind.Text => item.Text,
        _ => new JsonWriter(null, sort: false).Write(item),
    };

    private static JsonItem Value(string cell, bool onlyText) => cell switch
    {
        _ when onlyText => YamlScalar.Text(cell),
        "true" or "TRUE" or "True" => new(JsonKind.True),
        "false" or "FALSE" or "False" => new(JsonKind.False),
        _ when Number().IsMatch(cell) && cell.Count(char.IsAsciiDigit) <= MostDigits => new(JsonKind.Number, cell),
        _ => YamlScalar.Text(cell),
    };

    /// <summary>Not 007 and not 12E4, because those are ids.</summary>
    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?\z")]
    private static partial Regex Number();
}
