using System.Text;

namespace Kitbelt.Tools.Json;

/// <summary>Writes JSON in one style, with every number and text as it was.</summary>
/// <param name="indent">What each level starts with. Null for everything on one line, without comments.</param>
internal sealed class JsonWriter(string? indent, bool sort)
{
    private readonly StringBuilder _text = new();

    public string Write(JsonSource source)
    {
        if (!source.IsLines)
        {
            WriteEntries(source.Document, 0);
            return Finish();
        }

        var parts = source.Document.Entries.Select(entry =>
        {
            WriteEntries(new JsonItem(JsonKind.Array) { Entries = [entry] }, 0);
            return Finish();
        }).ToList();

        if (indent is not null)
        {
            parts.AddRange(source.Document.EndComments);
        }

        return string.Join('\n', parts);
    }

    public string Write(JsonItem item)
    {
        WriteItem(item, 0);
        return Finish();
    }

    private string Finish()
    {
        var text = _text.ToString();
        _text.Clear();
        return text;
    }

    private void WriteItem(JsonItem item, int level)
    {
        switch (item.Kind)
        {
            case JsonKind.Object:
                WriteContainer(item, '{', '}', level);
                break;
            case JsonKind.Array:
                WriteContainer(item, '[', ']', level);
                break;
            case JsonKind.Text:
                _text.Append('"').Append(item.Written).Append('"');
                break;
            case JsonKind.Number:
                _text.Append(item.Written);
                break;
            default:
                _text.Append(item.Kind switch
                {
                    JsonKind.True => "true",
                    JsonKind.False => "false",
                    _ => "null",
                });
                break;
        }
    }

    private void WriteContainer(JsonItem item, char open, char close, int level)
    {
        _text.Append(open);

        if (item.Entries.Count > 0 || (indent is not null && item.EndComments.Count > 0))
        {
            StartLine(level + 1);
            WriteEntries(item, level + 1);
            StartLine(level);
        }

        _text.Append(close);
    }

    private void WriteEntries(JsonItem item, int level)
    {
        IEnumerable<JsonEntry> entries = sort && item.Kind == JsonKind.Object
            ? item.Entries
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            : item.Entries;
        var left = item.Entries.Count;

        foreach (var entry in entries)
        {
            WriteComments(entry.Before, level);

            if (entry.WrittenName is not null)
            {
                _text.Append('"').Append(entry.WrittenName).Append(indent is null ? "\":" : "\": ");
            }

            WriteItem(entry.Value, level);

            if (--left > 0)
            {
                _text.Append(',');
            }

            if (indent is not null && entry.After.Count > 0)
            {
                _text.Append(' ').AppendJoin(' ', entry.After);
            }

            if (left > 0 || item.EndComments.Count > 0)
            {
                StartLine(level);
            }
        }

        WriteComments(item.EndComments, level, isEnd: true);
    }

    private void WriteComments(List<string> comments, int level, bool isEnd = false)
    {
        if (indent is null)
        {
            return;
        }

        for (var next = 0; next < comments.Count; next++)
        {
            _text.Append(comments[next]);

            if (!isEnd || next < comments.Count - 1)
            {
                StartLine(level);
            }
        }
    }

    private void StartLine(int level)
    {
        if (indent is null)
        {
            return;
        }

        _text.Append('\n');

        for (; level > 0; level--)
        {
            _text.Append(indent);
        }
    }
}
