namespace Kitbelt.Tools.Patterns;

internal enum PartKind
{
    Letter,
    Escape,
    Class,
    Comment,
    Open,
    Close,
}

/// <summary>Tells the brackets and slashes that mean something in a pattern from those that are only text.</summary>
internal static class PatternScan
{
    /// <summary>
    /// The parts of a pattern, one after the other. A class such as [a-z] and a comment are one part each,
    /// and reach to the end when they aren't closed.
    /// </summary>
    public static List<(PartKind Kind, int Start, int Length)> Parts(string text, int start, int end)
    {
        var parts = new List<(PartKind, int, int)>();

        for (var i = start; i < end;)
        {
            var (kind, next) = text[i] switch
            {
                '\\' => (PartKind.Escape, i + 2),
                '[' => (PartKind.Class, EndOfClass(text, i, end)),
                '(' when text.AsSpan(i, end - i).StartsWith("(?#") =>
                    (PartKind.Comment, text.IndexOf(')', i, end - i) is >= 0 and var close ? close + 1 : end),
                '(' => (PartKind.Open, i + 1),
                ')' => (PartKind.Close, i + 1),
                _ => (PartKind.Letter, i + 1),
            };

            next = Math.Min(next, end);
            parts.Add((kind, i, next - i));
            i = next;
        }

        return parts;
    }

    /// <summary>The first slash that ends a pattern, or -1. Those behind a backslash or in a class don't.</summary>
    public static int EndOfPattern(string text, int start)
    {
        foreach (var (kind, at, _) in Parts(text, start, text.Length))
        {
            if (kind == PartKind.Letter && text[at] == '/')
            {
                return at;
            }
        }

        return -1;
    }

    /// <summary>The last bracket that is never closed.</summary>
    public static int? Unclosed(string pattern)
    {
        var open = new Stack<int>();

        foreach (var (kind, at, _) in Parts(pattern, 0, pattern.Length))
        {
            if (kind == PartKind.Open)
            {
                open.Push(at);
            }
            else if (kind == PartKind.Close)
            {
                open.TryPop(out _);
            }
        }

        return open.TryPeek(out var last) ? last : null;
    }

    private static int EndOfClass(string text, int start, int end)
    {
        var i = start + 1;

        if (i < end && text[i] == '^')
        {
            i++;
        }

        // A ] right at the start is only a letter of the class.
        for (var first = i; i < end; i++)
        {
            if (text[i] == '\\')
            {
                i++;
            }
            else if (text[i] == ']' && i > first)
            {
                return i + 1;
            }
        }

        return end;
    }
}
