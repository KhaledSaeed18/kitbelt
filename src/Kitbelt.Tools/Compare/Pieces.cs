using System.Globalization;

namespace Kitbelt.Tools.Compare;

/// <summary>What counts as the same.</summary>
internal readonly record struct Sameness(bool IgnoreSpaces, bool IgnoreCase)
{
    /// <summary>Texts that count as the same become equal.</summary>
    public string Simplify(ReadOnlySpan<char> text)
    {
        var letters = new char[text.Length];
        var length = 0;

        foreach (var letter in text)
        {
            if (!IgnoreSpaces || !char.IsWhiteSpace(letter))
            {
                letters[length++] = IgnoreCase ? char.ToUpperInvariant(letter) : letter;
            }
        }

        return new string(letters, 0, length);
    }

    public bool AreSame(string first, string second) =>
        this == default ? first == second : Simplify(first) == Simplify(second);
}

/// <summary>Gives equal texts the same number, which is quick to compare.</summary>
internal sealed class Numbers(Sameness sameness)
{
    private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal);

    public int Of(ReadOnlySpan<char> text)
    {
        if (sameness != default)
        {
            text = sameness.Simplify(text);
        }

        var known = _numbers.GetAlternateLookup<ReadOnlySpan<char>>();

        if (!known.TryGetValue(text, out var number))
        {
            number = _numbers.Count;
            known[text] = number;
        }

        return number;
    }
}

/// <summary>A text cut into lines or words, with a number for each.</summary>
internal sealed record Pieces(string Text, int[] Starts, int[] Numbers)
{
    public int Count => Numbers.Length;

    /// <summary>The text of some pieces that follow each other, with what is between them.</summary>
    public ReadOnlySpan<char> Between(int start, int end) => Text.AsSpan(Starts[start]..Starts[end]);

    public ReadOnlySpan<char> this[int index] => Between(index, index + 1);

    public ReadOnlySpan<char> Line(int index) => this[index].TrimEnd('\n');

    public static Pieces Lines(string text, Numbers numbers)
    {
        var starts = new List<int> { 0 };
        var found = new List<int>();

        for (var start = 0; ;)
        {
            var end = text.IndexOf('\n', start);
            found.Add(numbers.Of(text.AsSpan(start..(end < 0 ? text.Length : end))));

            if (end < 0)
            {
                starts.Add(text.Length);
                return new Pieces(text, [.. starts], [.. found]);
            }

            starts.Add(start = end + 1);
        }
    }

    /// <summary>Words, spaces between them, and every other sign on its own.</summary>
    public static Pieces Words(string text, Numbers numbers)
    {
        var starts = new List<int> { 0 };
        var found = new List<int>();

        for (var start = 0; start < text.Length;)
        {
            var end = start + 1;

            if (IsWordLetter(text[start]))
            {
                while (end < text.Length && IsWordLetter(text[end]))
                {
                    end++;
                }
            }
            else if (IsSpace(text[start]))
            {
                while (end < text.Length && IsSpace(text[end]))
                {
                    end++;
                }
            }
            else if (char.IsHighSurrogate(text[start]) && end < text.Length && char.IsLowSurrogate(text[end]))
            {
                end++;
            }

            found.Add(numbers.Of(text.AsSpan(start..end)));
            starts.Add(start = end);
        }

        return new Pieces(text, [.. starts], [.. found]);
    }

    private static bool IsSpace(char letter) => letter != '\n' && char.IsWhiteSpace(letter);

    // Chinese and Japanese are written without spaces, so there every letter is on its own.
    private static bool IsWordLetter(char letter) =>
        letter == '_'
        || (char.IsLetterOrDigit(letter) && letter is not (>= '\u2E80' and <= '\uABFF'))
        || char.GetUnicodeCategory(letter) == UnicodeCategory.NonSpacingMark;
}
