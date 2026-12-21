using System.Text;

namespace Kitbelt.Tools.Base64;

/// <summary>Why a text can't be read as Base64.</summary>
/// <param name="position">Where the mistake is, counted in characters. Null when it is about all of the text.</param>
internal sealed class Base64Mistake(string message, int? position = null) : Exception(message)
{
    public int? Position { get; } = position;
}

/// <summary>What Base64 holds.</summary>
/// <param name="IsExact">
/// Whether it was written exactly as an encoder writes it: one alphabet, the right number of = or none,
/// and no stray bits at the end. A text that only happens to be made of the same letters rarely is.
/// </param>
/// <param name="HasSpaces">Whether spaces or tabs are inside it. Line breaks don't count.</param>
/// <param name="IsMarked">Whether it ends with = or starts with data:, which only Base64 does.</param>
internal sealed record Base64Bytes(byte[] Bytes, bool IsExact, bool HasSpaces, bool IsMarked);

/// <summary>Reads Base64 in both alphabets, with or without = at the end, and with line breaks.</summary>
internal static class Base64Reader
{
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    /// <exception cref="Base64Mistake">The text isn't Base64.</exception>
    public static Base64Bytes Read(string text)
    {
        var (start, end) = Inside(text);
        var beforeData = start;
        start = AfterDataMark(text, start, end);
        var letters = new StringBuilder(end - start);
        var hasSpaces = false;
        var standard = false;
        var forAddresses = false;
        var equals = 0;
        var firstEquals = -1;
        var last = -1;

        for (var at = start; at < end; at++)
        {
            var letter = text[at];

            if (letter is '\n' or '\r')
            {
                continue;
            }

            if (letter is ' ' or '\t')
            {
                hasSpaces = true;
                continue;
            }

            if (letter == '=')
            {
                firstEquals = equals++ == 0 ? at : firstEquals;
                continue;
            }

            if (equals > 0)
            {
                throw new Base64Mistake("An = can only be at the end.", firstEquals);
            }

            if (letter is '-' or '_')
            {
                forAddresses = true;
                letter = letter == '-' ? '+' : '/';
            }
            else if (letter is '+' or '/')
            {
                standard = true;
            }
            else if (!char.IsAsciiLetterOrDigit(letter))
            {
                throw new Base64Mistake($"Base64 can't contain {Show(text, at)}.", at);
            }

            letters.Append(letter);
            last = at;
        }

        var missing = (4 - letters.Length % 4) % 4;

        if (missing == 3)
        {
            throw new Base64Mistake("The last letter is one too many, or the one after it is missing.", last);
        }

        var bytes = Convert.FromBase64String(letters.Append('=', missing).ToString());
        var isExact = !(standard && forAddresses)
            && (equals == 0 || equals == missing)
            && StrayBits(letters, missing) == 0;

        return new Base64Bytes(bytes, isExact, hasSpaces, equals > 0 || start > beforeData);
    }

    /// <summary>Leaves out quotes and a comma around it, as when it is copied out of code.</summary>
    private static (int Start, int End) Inside(string text)
    {
        var start = 0;
        var end = text.Length;

        while (start < end && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        while (end > start && (char.IsWhiteSpace(text[end - 1]) || text[end - 1] is ',' or ';'))
        {
            end--;
        }

        if (end - start >= 2 && text[start] is '"' or '\'' or '`' && text[end - 1] == text[start])
        {
            start++;
            end--;
        }

        return (start, end);
    }

    /// <summary>Web pages write small files as data:text/plain;base64,SGVsbG8=</summary>
    private static int AfterDataMark(string text, int start, int end)
    {
        const string mark = ";base64,";
        var inside = text.AsSpan(start, end - start);

        return inside.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            && inside.IndexOf(',') is >= 0 and var comma
            && inside[..(comma + 1)].EndsWith(mark, StringComparison.OrdinalIgnoreCase)
                ? start + comma + 1
                : start;
    }

    /// <summary>The bits of the last letter that don't fit into a whole byte. An encoder makes them 0.</summary>
    private static int StrayBits(StringBuilder letters, int missing)
    {
        if (missing == 0)
        {
            return 0;
        }

        var value = Letters.IndexOf(letters[^(missing + 1)], StringComparison.Ordinal);

        return missing == 2 ? value & 0b1111 : value & 0b11;
    }

    private static string Show(string text, int at) => text[at] switch
    {
        '"' or '\'' or '`' => $"a quote ({text[at]})",
        var letter when char.IsHighSurrogate(letter) && at + 1 < text.Length => text.Substring(at, 2),
        var letter when char.IsControl(letter) => $"the invisible character U+{(int)letter:X4}",
        var letter => letter.ToString(),
    };
}
