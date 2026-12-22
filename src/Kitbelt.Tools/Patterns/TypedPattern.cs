using System.Text;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Patterns;

/// <summary>
/// A pattern as people type and paste it: on its own, as /pattern/flags like in JavaScript, or as
/// s/old/new/ like in sed. Names of groups may be written as in Python.
/// </summary>
/// <param name="Pattern">In the form .NET reads.</param>
/// <param name="Replacement">What to put in place of each match, in the form .NET reads.</param>
/// <param name="IsExact">Whether the flags say everything, so no option may change what it finds.</param>
internal sealed partial record TypedPattern(string Pattern, string? Replacement, RegexOptions Flags, bool IsExact)
{
    private const string KnownFlags = "gimsu";

    // Where each character of the pattern was typed.
    private int[] Places { get; init; } = [];

    public static TypedPattern Read(string typed)
    {
        if (typed.StartsWith("s/", StringComparison.Ordinal)
            && PatternScan.EndOfPattern(typed, 2) is > 2 and var middle
            && EndOfReplacement(typed, middle + 1) is >= 0 and var last
            && ReadFlags(typed[(last + 1)..]) is { } sedFlags)
        {
            return Create(typed, 2, middle, ReadReplacement(typed[(middle + 1)..last]), sedFlags, isExact: false);
        }

        if (typed.StartsWith('/')
            && PatternScan.EndOfPattern(typed, 1) is > 1 and var end
            && ReadFlags(typed[(end + 1)..]) is { } flags)
        {
            return Create(typed, 1, end, replacement: null, flags, isExact: true);
        }

        return Create(typed, 0, typed.Length, replacement: null, RegexOptions.None, isExact: false);
    }

    /// <summary>Whether a text is clearly a pattern, and not a path, JSON or a sentence.</summary>
    public static bool LooksLikeOne(string text)
    {
        const int maxLength = 1000;
        var trimmed = text.AsSpan().Trim();

        if (trimmed.Length is 0 or > maxLength || trimmed.Contains('\n') || trimmed[0] == '{' || StartOfPath().IsMatch(trimmed))
        {
            return false;
        }

        var typed = Read(trimmed.ToString());

        // A path such as /usr/ is written the same way, so there has to be a flag or a sign.
        var isClear = typed.Replacement is not null
            || (typed.IsExact ? !trimmed.EndsWith("/") || typed.Pattern.AsSpan().ContainsAny(@"\^$*+?()[]|") : ClearSign().IsMatch(typed.Pattern));

        if (!isClear)
        {
            return false;
        }

        try
        {
            _ = new Regex(typed.Pattern, RegexOptions.CultureInvariant);
            return true;
        }
        catch (RegexParseException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"\A""?([A-Za-z]:|\\)\\")]
    private static partial Regex StartOfPath();

    /// <summary>^...$, a group such as (?:...), or a repeated class such as \d+ or [a-z]*.</summary>
    [GeneratedRegex(@"\A\^.+\$\z|\(\?[:=!<iPms]|\\[dwsDWS][+*?{]|\[[^\]\s]+\][+*{]")]
    private static partial Regex ClearSign();

    /// <summary>Where a character of the pattern is in what was typed.</summary>
    public int PlaceOf(int position) => Places[Math.Clamp(position, 0, Places.Length - 1)];

    private static TypedPattern Create(
        string typed, int start, int end, string? replacement, RegexOptions flags, bool isExact)
    {
        var pattern = new StringBuilder(end - start);
        var places = new List<int>(end - start + 1);

        void Add(string text, int place)
        {
            pattern.Append(text);
            places.AddRange(Enumerable.Repeat(place, text.Length));
        }

        var parts = PatternScan.Parts(typed, start, end);

        for (var i = 0; i < parts.Count; i++)
        {
            var (kind, at, length) = parts[i];
            var rest = typed.AsSpan(at, end - at);

            // Python writes (?P<name>...) and (?P=name), and .NET (?<name>...) and \k<name>.
            if (kind == PartKind.Open && rest.StartsWith("(?P<"))
            {
                Add("(?", at);
                i += 2;
            }
            else if (kind == PartKind.Open && rest.StartsWith("(?P=")
                && rest.IndexOf(')') is > 4 and var close && IsName(rest[4..close]))
            {
                Add($@"\k<{rest[4..close]}>", at);
                while (parts[i].Start < at + close)
                {
                    i++;
                }
            }
            else
            {
                for (var letter = at; letter < at + length; letter++)
                {
                    pattern.Append(typed[letter]);
                    places.Add(letter);
                }
            }
        }

        places.Add(end);
        return new TypedPattern(pattern.ToString(), replacement, flags, isExact) { Places = [.. places] };
    }

    /// <summary>In (?P=a\) or (?P=a[), the bracket doesn't close the group.</summary>
    private static bool IsName(ReadOnlySpan<char> text)
    {
        foreach (var letter in text)
        {
            if (!char.IsLetterOrDigit(letter) && letter != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static RegexOptions? ReadFlags(string letters)
    {
        if (letters.Distinct().Count() != letters.Length || !letters.All(KnownFlags.Contains))
        {
            return null;
        }

        // Every match is always shown, and every letter is always read as Unicode, so g and u add nothing.
        return (letters.Contains('i') ? RegexOptions.IgnoreCase : RegexOptions.None)
            | (letters.Contains('m') ? RegexOptions.Multiline : RegexOptions.None)
            | (letters.Contains('s') ? RegexOptions.Singleline : RegexOptions.None);
    }

    private static int EndOfReplacement(string typed, int start)
    {
        for (var i = start; i < typed.Length; i++)
        {
            if (typed[i] == '\\')
            {
                i++;
            }
            else if (typed[i] == '/')
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Reads \n and \t, which a box of one line can't hold, \1 from sed and $&lt;name&gt; from JavaScript.
    /// </summary>
    private static string ReadReplacement(string typed)
    {
        var text = new StringBuilder(typed.Length);

        for (var i = 0; i < typed.Length; i++)
        {
            var next = i + 1 < typed.Length ? typed[i + 1] : '\0';

            if (typed[i] == '$' && next == '$')
            {
                text.Append("$$");
                i++;
            }
            else if (typed[i] == '$' && next == '<' && typed.IndexOf('>', i) is > 0 and var close)
            {
                text.Append("${").Append(typed, i + 2, close - i - 2).Append('}');
                i = close;
            }
            else if (typed[i] == '\\' && next != '\0')
            {
                text.Append(next switch
                {
                    'n' => "\n",
                    'r' => "\r",
                    't' => "\t",
                    '$' => "$$",
                    '/' or '\\' => next.ToString(),
                    >= '0' and <= '9' => $"${{{next}}}",
                    _ => $@"\{next}",
                });
                i++;
            }
            else
            {
                text.Append(typed[i]);
            }
        }

        return text.ToString();
    }
}
