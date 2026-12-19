namespace Kitbelt.Core;

/// <summary>
/// As much of a text as a text box can show at once. It would need many seconds for a huge one.
/// </summary>
/// <param name="HasLongLines">Whether a line is so long that nobody would scroll to its end.</param>
public sealed record TextStart(string Text, bool IsCut, bool HasLongLines)
{
    private const int MaxLength = 200_000;
    private const int MaxLine = 30_000;
    private const int LongLine = 2_000;

    public static TextStart Of(string text)
    {
        var longest = LongestLine(text);
        var length = Math.Min(text.Length, longest > MaxLine ? MaxLine : MaxLength);

        // Half an emoji would show as an error sign.
        if (length < text.Length && char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return new TextStart(text[..length], length < text.Length, longest > LongLine);
    }

    private static int LongestLine(string text)
    {
        var longest = 0;

        foreach (var line in text.AsSpan().Split('\n'))
        {
            longest = Math.Max(longest, text.AsSpan(line).Length);
        }

        return longest;
    }
}
