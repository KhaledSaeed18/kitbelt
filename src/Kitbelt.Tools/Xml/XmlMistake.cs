using System.Text.RegularExpressions;
using System.Xml;

namespace Kitbelt.Tools.Xml;

/// <summary>Why a text isn't XML, in words that help to repair it.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed partial class XmlMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;

    public static XmlMistake From(string text, XmlException problem)
    {
        var at = PositionOf(text, problem.LineNumber, problem.LinePosition);

        return FindTag(text, at) ?? new(Clean(problem.Message), at);
    }

    /// <summary>Lines and characters of a line are counted from 1.</summary>
    public static int PositionOf(string text, int line, int character)
    {
        var at = 0;

        for (; line > 1; line--)
        {
            // A single \r ends a line too, but only in files from very old programs.
            var end = text.IndexOf('\n', at);

            if (end < 0)
            {
                break;
            }

            at = end + 1;
        }

        return Math.Clamp(at + character - 1, 0, text.Length);
    }

    /// <summary>The reader's own words, without the position it adds at the end.</summary>
    public static string Clean(string message) => Place().Replace(message, "");

    /// <summary>
    /// A tag that isn't closed is what goes wrong most often. The reader reports it where it noticed, which can be
    /// far from the tag.
    /// </summary>
    private static XmlMistake? FindTag(string text, int until)
    {
        var open = new Stack<(string Name, int Position)>();
        var isDone = false;

        foreach (var part in XmlParts.Of(text))
        {
            if (part.Position > until)
            {
                return null;
            }

            if (part.Kind == XmlPartKind.Broken)
            {
                return new("This < isn't the start of a tag, or the tag is never closed with a >. As a character it is written as &lt;.", part.Position);
            }

            if (isDone && part.Kind is (XmlPartKind.Start or XmlPartKind.Empty))
            {
                return new("Only one element can stand at the top, and this is a second one.", part.Position);
            }

            isDone |= part.Kind == XmlPartKind.Empty && open.Count == 0;

            if (part.Kind == XmlPartKind.Start)
            {
                open.Push((XmlParts.NameIn(part.Text), part.Position));
            }
            else if (part.Kind == XmlPartKind.End)
            {
                var name = XmlParts.NameIn(part.Text);

                if (open.Count == 0)
                {
                    return new($"</{name}> closes a tag that was never opened.", part.Position);
                }

                if (open.Peek().Name != name)
                {
                    return new($"</{name}> doesn't fit <{open.Peek().Name}>, which is still open.", part.Position);
                }

                open.Pop();
                isDone |= open.Count == 0;
            }
        }

        return open.TryPeek(out var last) && until >= text.TrimEnd().Length - 1 ? new($"<{last.Name}> is never closed.", last.Position) : null;
    }

    [GeneratedRegex(@" Line \d+, position \d+\.\z")]
    private static partial Regex Place();
}
