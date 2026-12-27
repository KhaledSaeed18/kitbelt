namespace Kitbelt.Tools.Xml;

internal enum XmlPartKind
{
    Text,
    Start,
    End,
    Empty,

    /// <summary>A comment, an instruction such as the first line, or a DOCTYPE.</summary>
    Other,

    /// <summary>Belongs to the text around it.</summary>
    CData,

    /// <summary>Starts like a tag, and never ends.</summary>
    Broken,
}

internal sealed record XmlPart(XmlPartKind Kind, string Text, int Position);

/// <summary>
/// Splits XML into its tags and texts, each one as it was written. It doesn't check them: that is what the
/// reader of .NET does.
/// </summary>
internal static class XmlParts
{
    public static IEnumerable<XmlPart> Of(string text)
    {
        for (var at = 0; at < text.Length;)
        {
            var (kind, end) = Next(text, at);
            yield return new(kind, text[at..end], at);
            at = end;
        }
    }

    public static string NameIn(string tag)
    {
        var name = tag.AsSpan().TrimStart("</");
        var end = name.IndexOfAny(" \t\r\n/>");
        return (end < 0 ? name : name[..end]).ToString();
    }

    private static (XmlPartKind Kind, int End) Next(string text, int at)
    {
        var rest = text.AsSpan(at);

        if (rest[0] != '<')
        {
            var next = rest.IndexOf('<');
            return (XmlPartKind.Text, next < 0 ? text.Length : at + next);
        }

        if (rest.StartsWith("<!--"))
        {
            return Until("-->", 4, XmlPartKind.Other);
        }

        if (rest.StartsWith("<![CDATA["))
        {
            return Until("]]>", 9, XmlPartKind.CData);
        }

        if (rest.StartsWith("<?"))
        {
            return Until("?>", 2, XmlPartKind.Other);
        }

        if (at + 1 == text.Length || !(char.IsLetter(text[at + 1]) || text[at + 1] is '_' or ':' or '/' or '!'))
        {
            return (XmlPartKind.Broken, text.Length);
        }

        // A > can also stand in quotes, and a DOCTYPE can have more tags in brackets.
        var (quote, depth) = ('\0', 0);

        for (var i = at + 1; i < text.Length; i++)
        {
            var letter = text[i];

            if (quote != '\0')
            {
                quote = letter == quote ? '\0' : quote;
            }
            else if (letter is '"' or '\'')
            {
                quote = letter;
            }
            else if (letter is '[' && text[at + 1] == '!')
            {
                depth++;
            }
            else if (letter is ']' && depth > 0)
            {
                depth--;
            }
            else if (letter == '>' && depth == 0)
            {
                return (text[at + 1] switch
                {
                    '!' => XmlPartKind.Other,
                    '/' => XmlPartKind.End,
                    _ => text[i - 1] == '/' ? XmlPartKind.Empty : XmlPartKind.Start,
                }, i + 1);
            }
        }

        return (XmlPartKind.Broken, text.Length);

        (XmlPartKind, int) Until(string end, int from, XmlPartKind kind)
        {
            var found = text.IndexOf(end, Math.Min(at + from, text.Length), StringComparison.Ordinal);
            return found < 0 ? (XmlPartKind.Broken, text.Length) : (kind, found + end.Length);
        }
    }
}
