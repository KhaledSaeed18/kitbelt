using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Toml;

/// <summary>Writes JSON values as TOML, with a table for each object.</summary>
internal sealed partial class TomlWriter
{
    private readonly StringBuilder _text = new();

    /// <summary>Whether something was null. TOML has nothing like it, so it is left out.</summary>
    public bool LeftOutNull { get; private set; }

    /// <exception cref="TomlMistake">TOML can't begin with it.</exception>
    public string Write(JsonItem root)
    {
        if (root.Kind != JsonKind.Object)
        {
            throw new TomlMistake("TOML needs names at the start, and this has none. Put it into an object, such as { \"items\": [] }.", 0);
        }

        WriteTable(root, "");
        return _text.ToString().Trim('\n');
    }

    /// <summary>First what is in the table itself, because after the head of another one it would belong to that.</summary>
    private void WriteTable(JsonItem table, string path)
    {
        var entries = Entries(table);

        foreach (var entry in entries.Where(entry => !IsTable(entry.Value) && !IsListOfTables(entry.Value)))
        {
            _text.Append(Name(entry.Name!)).Append(" = ").Append(Value(entry.Value)).Append('\n');
        }

        foreach (var entry in entries)
        {
            var own = path.Length == 0 ? Name(entry.Name!) : $"{path}.{Name(entry.Name!)}";

            if (IsTable(entry.Value))
            {
                // A table that only holds other tables doesn't need a head.
                if (entry.Value.Entries.Count == 0 || Entries(entry.Value).Any(inside => !IsTable(inside.Value) && !IsListOfTables(inside.Value)))
                {
                    _text.Append(CultureInfo.InvariantCulture, $"\n[{own}]\n");
                }

                WriteTable(entry.Value, own);
            }
            else if (IsListOfTables(entry.Value))
            {
                foreach (var one in entry.Value.Entries)
                {
                    _text.Append(CultureInfo.InvariantCulture, $"\n[[{own}]]\n");
                    WriteTable(one.Value, own);
                }
            }
        }
    }

    /// <summary>A name that is there twice counts once, with its last value, as in JavaScript.</summary>
    private List<JsonEntry> Entries(JsonItem table)
    {
        LeftOutNull |= table.Entries.Exists(entry => entry.Value.Kind == JsonKind.Null);
        return [.. table.Entries.AsEnumerable().Reverse().DistinctBy(entry => entry.Name).Reverse().Where(entry => entry.Value.Kind != JsonKind.Null)];
    }

    private static bool IsTable(JsonItem item) => item.Kind == JsonKind.Object;

    private static bool IsListOfTables(JsonItem item) => item.Kind == JsonKind.Array && item.Entries.Count > 0 && item.Entries.TrueForAll(entry => IsTable(entry.Value));

    private string Value(JsonItem item)
    {
        switch (item.Kind)
        {
            case JsonKind.True:
                return "true";

            case JsonKind.False:
                return "false";

            case JsonKind.Number:
                // Whole numbers have 64 bits there. A larger one stays exact only as a text.
                return item.Written.AsSpan().ContainsAny('.', 'e', 'E') || long.TryParse(item.Written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
                    ? item.Written : Quote(item.Written);

            case JsonKind.Text:
                return Text(item.Text);

            case JsonKind.Array:
                var values = item.Entries.Where(entry => entry.Value.Kind != JsonKind.Null).Select(entry => Value(entry.Value)).ToArray();
                LeftOutNull |= values.Length < item.Entries.Count;
                var line = $"[{string.Join(", ", values)}]";
                return line.Length <= 100 && !line.Contains('\n') ? line : $"[\n{string.Concat(values.Select(value => $"  {value},\n"))}]";

            default:
                var parts = Entries(item).Select(entry => $"{Name(entry.Name!)} = {Value(entry.Value)}").ToArray();
                return parts.Length == 0 ? "{}" : $"{{ {string.Join(", ", parts)} }}";
        }
    }

    private static string Name(string name) => Plain().IsMatch(name) ? name : Quote(name);

    private static string Text(string text) =>
        text.Contains('\n') && !text.Contains('\r') ? $"\"\"\"\n{Escape(text, keepLines: true)}\"\"\""
        // Paths and patterns stay readable between single quotes.
        : text.Contains('\\') && !text.Contains('\'') && !text.Any(char.IsControl) ? $"'{text}'"
        : Quote(text);

    private static string Quote(string text) => $"\"{Escape(text, keepLines: false)}\"";

    private static string Escape(string text, bool keepLines)
    {
        var result = new StringBuilder(text.Length);

        foreach (var letter in text)
        {
            _ = letter switch
            {
                '"' => result.Append("\\\""),
                '\\' => result.Append(@"\\"),
                '\n' when keepLines => result.Append('\n'),
                '\n' => result.Append(@"\n"),
                '\r' => result.Append(@"\r"),
                '\t' => result.Append(@"\t"),
                < ' ' or '\x7F' => result.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:X4}"),
                _ => result.Append(letter),
            };
        }

        return result.ToString();
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_-]+\z")]
    private static partial Regex Plain();
}
