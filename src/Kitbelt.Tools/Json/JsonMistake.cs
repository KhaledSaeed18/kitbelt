using System.Text;
using System.Text.Json;

namespace Kitbelt.Tools.Json;

/// <summary>Why a text isn't JSON, in words that help to repair it.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class JsonMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;

    /// <param name="problem">What the JSON reader says.</param>
    /// <param name="end">Where the last part that could be read ends, in bytes.</param>
    /// <param name="open">The containers that were open then, and where they start, in bytes.</param>
    public static JsonMistake From(
        string text, byte[] bytes, JsonException problem, int end, Stack<(JsonItem Item, int Start)> open)
    {
        int ToCharacters(int count) => Encoding.UTF8.GetCharCount(bytes, 0, Math.Min(count, bytes.Length));

        var lastEnd = ToCharacters(end);
        var start = SkipBetween(text, lastEnd);
        var isOpen = open.Count > 1;
        var (container, containerStart) = open.Peek();
        var bracket = container.Kind == JsonKind.Object ? '{' : '[';

        if (JsonSource.IsCutOff(bytes))
        {
            return start < text.Length && text[start] == '"' ? new("This text is never closed with a \".", start)
                : isOpen ? new($"This {bracket} is never closed.", ToCharacters(containerStart))
                : new("The JSON stops too early.", text.Length);
        }

        var at = ToCharacters(FindByte(bytes, problem));
        var found = at < text.Length ? text[at] : '\0';
        var before = text.AsSpan(0, at).TrimEnd();
        var afterValue = before.Length == lastEnd && lastEnd > 0 && !",:[{".Contains(before[^1]);

        if (InText(text, start, at))
        {
            return found switch
            {
                '\n' => new("This text isn't closed with a \" on the same line.", start),
                < ' ' => new("Tabs and other control characters inside a text have to be escaped, such as \\t.", at),
                _ when text[at - 1] == '\\' => new($"\\{found} isn't an escape that JSON knows.", at - 1),
                _ => new(Clean(problem), at),
            };
        }

        if (found is '[' or '{' && !afterValue && open.Count > JsonSource.MaxDepth)
        {
            return new("There are more than 1,000 brackets inside each other here, which is too much for Kitbelt.", at);
        }

        if (found is '“' or '”' or '„' or '‘' or '’')
        {
            return new("Curly quotes don't work in JSON. Use straight ones: \".", at);
        }

        if (found == '\'')
        {
            return new("Single quotes don't work in JSON. Use double ones: \".", at);
        }

        if (afterValue && !isOpen)
        {
            return new("The JSON ends before this. Only one value can stand at the top.", at);
        }

        if (found is '}' or ']' && isOpen && found != (bracket == '{' ? '}' : ']'))
        {
            return new($"This {found} doesn't fit the {bracket} that is open.", at);
        }

        if (found is '}' or ']' && before.EndsWith(":"))
        {
            return new("A value is missing here.", at);
        }

        if (found == ',')
        {
            return new("There is a comma too many here.", at);
        }

        if (afterValue)
        {
            return new("A comma is missing before this.", at);
        }

        if (before.EndsWith("\""))
        {
            return new("A colon is missing after the name.", at);
        }

        var word = WordAt(text, start);
        return word.Length > 0 ? new($"{word} isn't a JSON value. Names and texts need double quotes.", start)
            : start < text.Length && (char.IsAsciiDigit(text[start]) || text[start] is '-' or '+' or '.')
                ? new("This isn't a number as JSON writes it, such as 12, -0.5 or 1e3.", at)
            : new(Clean(problem), at);
    }

    private static int FindByte(byte[] bytes, JsonException problem)
    {
        var at = 0;

        for (var line = problem.LineNumber ?? 0; line > 0; line--)
        {
            at += Array.IndexOf(bytes, (byte)'\n', at) - at + 1;
        }

        return at + (int)(problem.BytePositionInLine ?? 0);
    }

    private static int SkipBetween(string text, int at)
    {
        while (at < text.Length && (char.IsWhiteSpace(text[at]) || text[at] is ',' or ':'))
        {
            at++;
        }

        return at;
    }

    /// <summary>Whether a text starts at the first position and isn't closed before the second one.</summary>
    private static bool InText(string text, int start, int at)
    {
        if (start >= at || text[start] != '"')
        {
            return false;
        }

        for (var next = start + 1; next < at; next++)
        {
            if (text[next] == '"')
            {
                return false;
            }

            if (text[next] == '\\')
            {
                next++;
            }
        }

        return at < text.Length;
    }

    /// <summary>A word such as undefined or NaN. Numbers aren't words.</summary>
    private static string WordAt(string text, int start)
    {
        var end = start;

        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '$'))
        {
            end++;
        }

        return end > start && !char.IsDigit(text[start]) ? text[start..end] : "";
    }

    /// <summary>The reader's own words, without the position it adds at the end.</summary>
    private static string Clean(JsonException problem)
    {
        var end = problem.Message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        return end < 0 ? problem.Message : problem.Message[..end];
    }
}
