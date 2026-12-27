using System.Text;

namespace Kitbelt.Tools.Xml;

/// <summary>
/// Puts every element on a line of its own. Quotes, entities and texts stay as they were written, and where text
/// stands next to a tag nothing moves, because every space counts there.
/// </summary>
/// <param name="indent">What each level starts with. Null for everything on one line.</param>
internal sealed class XmlFormatter(string? indent)
{
    private readonly StringBuilder _text = new();

    /// <param name="text">Has to be well-formed.</param>
    public string Write(string text)
    {
        var parts = XmlParts.Of(text).ToList();
        var ends = Ends(parts);
        var level = 0;

        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];

            switch (part.Kind)
            {
                case XmlPartKind.Start when IsFixed(parts, ends, i):
                    // From here to its end tag it is one piece.
                    Line(level, Tidy(part.Text));

                    for (var end = ends[i]; i < end;)
                    {
                        var next = parts[++i];
                        _text.Append(next.Kind is XmlPartKind.Start or XmlPartKind.End or XmlPartKind.Empty ? Tidy(next.Text) : next.Text);
                    }

                    break;
                case XmlPartKind.Start:
                    Line(level++, Tidy(part.Text));
                    break;
                case XmlPartKind.End:
                    Line(--level, Tidy(part.Text));
                    break;
                case XmlPartKind.Empty:
                    Line(level, Tidy(part.Text));
                    break;
                case XmlPartKind.Other:
                    Line(level, part.Text);
                    break;
            }
        }

        return _text.ToString();
    }

    private void Line(int level, string text)
    {
        if (indent is not null && _text.Length > 0)
        {
            _text.Append('\n');

            for (; level > 0; level--)
            {
                _text.Append(indent);
            }
        }

        _text.Append(text);
    }

    /// <summary>The end tag of every start tag, by their places in the list.</summary>
    private static Dictionary<int, int> Ends(List<XmlPart> parts)
    {
        var ends = new Dictionary<int, int>();
        var open = new Stack<int>();

        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Kind == XmlPartKind.Start)
            {
                open.Push(i);
            }
            else if (parts[i].Kind == XmlPartKind.End)
            {
                ends[open.Pop()] = i;
            }
        }

        return ends;
    }

    /// <summary>Whether there is text right inside of it, or nothing else, or it says itself that its spaces count.</summary>
    private static bool IsFixed(List<XmlPart> parts, Dictionary<int, int> ends, int start)
    {
        if (!parts.Take((start + 1)..ends[start]).Any(part => part.Kind != XmlPartKind.Text)
            || (parts[start].Text.Contains("xml:space") && parts[start].Text.Contains("preserve")))
        {
            return true;
        }

        for (var i = start + 1; i < ends[start]; i++)
        {
            if (parts[i].Kind == XmlPartKind.CData || (parts[i].Kind == XmlPartKind.Text && !string.IsNullOrWhiteSpace(parts[i].Text)))
            {
                return true;
            }

            // What is in the elements inside is their own.
            i = parts[i].Kind == XmlPartKind.Start ? ends[i] : i;
        }

        return false;
    }

    /// <summary>One space between the attributes, and none before the end.</summary>
    private static string Tidy(string tag)
    {
        var result = new StringBuilder(tag.Length);
        var quote = '\0';

        foreach (var letter in tag)
        {
            if (quote != '\0')
            {
                quote = letter == quote ? '\0' : quote;
                result.Append(letter);
                continue;
            }

            if (letter is ' ' or '\t' or '\r' or '\n')
            {
                if (result[^1] is not (' ' or '='))
                {
                    result.Append(' ');
                }

                continue;
            }

            if (letter is '=' or '>' or '/' && result[^1] == ' ')
            {
                result.Length--;
            }

            quote = letter is '"' or '\'' ? letter : '\0';
            result.Append(letter);
        }

        return result.ToString();
    }
}
