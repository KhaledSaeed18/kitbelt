using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Yaml;

/// <summary>
/// Writes JSON values as YAML. Numbers stay as they are, and a text gets quotes only where YAML, or an
/// old reader of YAML 1.1, would take it for something else.
/// </summary>
/// <param name="indent">How many spaces each level of objects gets.</param>
internal sealed partial class YamlWriter(int indent)
{
    private const string Dash = "- ";

    // A longer name has to be announced with a question mark.
    private const int MaxName = 1000;

    private readonly StringBuilder _text = new();

    // Whether the last value is a text whose own line end is still to be written.
    private bool _isLineOpen;

    public string Write(JsonItem item)
    {
        _text.Clear();
        WriteHere(item, 0, indent);

        return _text.Append(_isLineOpen ? "\n" : "").ToString();
    }

    /// <summary>Writes a value that starts where the text is now.</summary>
    /// <param name="column">Where its next lines start.</param>
    /// <param name="textColumn">Where they start when it is a text of several lines.</param>
    private void WriteHere(JsonItem item, int column, int textColumn)
    {
        if (item.Entries.Count == 0)
        {
            WriteValue(item, textColumn);
            return;
        }

        // YAML doesn't allow a name twice. The last one counts, as in JavaScript.
        var entries = item.Kind == JsonKind.Object
            ? item.Entries.AsEnumerable().Reverse().DistinctBy(entry => entry.Name).Reverse()
            : item.Entries;
        var isFirst = true;

        foreach (var entry in entries)
        {
            if (!isFirst)
            {
                StartLine(column);
            }

            isFirst = false;

            if (entry.Name is null)
            {
                _text.Append(Dash);
                WriteHere(entry.Value, column + Dash.Length, column + Dash.Length);
            }
            else
            {
                WriteName(entry.Name, column);
                WriteBehindName(entry.Value, column + indent);
            }
        }
    }

    private void WriteName(string name, int column)
    {
        // Some readers take a * in a name for a reference, even after other words.
        var written = IsPlain(name) && !name.Contains('*') ? name : Quote(name);

        if (written.Length > MaxName)
        {
            _text.Append("? ").Append(written);
            StartLine(column);
        }
        else
        {
            _text.Append(written);
        }

        _text.Append(':');
    }

    private void WriteBehindName(JsonItem value, int column)
    {
        if (value.Entries.Count > 0)
        {
            StartLine(column);
        }
        else
        {
            _text.Append(' ');
        }

        WriteHere(value, column, column);
    }

    private void WriteValue(JsonItem value, int textColumn)
    {
        _isLineOpen = false;

        if (value.Kind == JsonKind.Text && IsBlock(value.Text))
        {
            WriteBlock(value.Text, textColumn);
            return;
        }

        _text.Append(value.Kind switch
        {
            JsonKind.Object => "{}",
            JsonKind.Array => "[]",
            JsonKind.Text => IsPlain(value.Text) ? value.Text : Quote(value.Text),
            JsonKind.Number => value.Written,
            JsonKind.True => "true",
            JsonKind.False => "false",
            _ => "null",
        });
    }

    /// <summary>Keeps several lines readable. With |- there is no line end after the last one.</summary>
    private void WriteBlock(string text, int column)
    {
        var endsLine = text.EndsWith('\n');
        _isLineOpen = endsLine;
        _text.Append(endsLine ? "|" : "|-");

        foreach (var line in (endsLine ? text[..^1] : text).Split('\n'))
        {
            StartLine(line.Length == 0 ? 0 : column);
            _text.Append(line);
        }
    }

    private void StartLine(int column) => _text.Append('\n').Append(' ', column);

    private static bool IsBlock(string text) =>
        text.Contains('\n')
        && !char.IsWhiteSpace(text[0])
        && !text.EndsWith("\n\n", StringComparison.Ordinal)
        && text.Split('\n').All(line => line.Length == 0 || !string.IsNullOrWhiteSpace(line))
        && !Unprintable().IsMatch(text);

    private static bool IsPlain(string text) =>
        text.Length > 0
        && text.AsSpan().IndexOfAny('\n', '\t') < 0
        && !NeedsQuotes().IsMatch(text)
        && !Unprintable().IsMatch(text)
        && YamlScalar.Read(text).Kind == JsonKind.Text;

    private static string Quote(string text) =>
        '"' + Unprintable().Replace(
            YamlScalar.Escape(text),
            match => string.Create(CultureInfo.InvariantCulture, $"\\u{(int)match.Value[0]:x4}")) + '"';

    /// <summary>
    /// In this order: a character that means something at the start, a space at the end, a colon or #
    /// that would end the text, the end of a document, and what YAML 1.1 takes for a number, a date,
    /// true or false.
    /// </summary>
    [GeneratedRegex(
        @"^[-?:,\[\]{}#&*!|>'""%@`\s=]|\s\z|:(\s|\z)|\s\#|^\.\.\.|^<<\z"
        + @"|^[+.]?[0-9][-+0-9_:.,eExXoOa-fA-FTtZz ]*\z|^[+.][-+0-9_.]*\z|^\+?\.(inf|nan)\z|^(y|n|yes|no|on|off)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NeedsQuotes();

    /// <summary>Characters nobody would see, and halves of emoji.</summary>
    [GeneratedRegex(
        @"[\x00-\x08\x0B-\x1F\x7F-\x9F\u2028\u2029\uFEFF\uFFFE\uFFFF]"
        + @"|[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex Unprintable();
}
