using System.Globalization;

namespace Kitbelt.Tools.Calculate;

/// <param name="position">Where the mistake is, counted in characters from the start of the line.</param>
internal sealed class SumMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

internal enum SumWordKind
{
    Number,
    Name,
    Sign,
    End,
}

/// <summary>A number, a name or a sign in a sum.</summary>
/// <param name="At">Where it starts.</param>
internal sealed record SumWord(SumWordKind Kind, string Text, int At)
{
    // Other ways to write the same.
    private static readonly Dictionary<char, char> Signs = new()
    {
        ['+'] = '+', ['-'] = '-', ['−'] = '-', ['–'] = '-', ['*'] = '*', ['×'] = '*', ['·'] = '*', ['/'] = '/', ['÷'] = '/',
        ['^'] = '^', ['%'] = '%', ['('] = '(', [')'] = ')', ['='] = '=',
    };

    // People and programs put them between thousands.
    private const string Gaps = "'\u2019\u00A0\u2009\u202F";

    public Exact? Number { get; init; }

    /// <summary>What had to be guessed, in a few words.</summary>
    public string? Note { get; init; }

    /// <exception cref="SumMistake">Something in it can't be a part of a sum.</exception>
    public static List<SumWord> ReadAll(string line, int start)
    {
        var words = new List<SumWord>();
        var at = start;

        while (at < line.Length)
        {
            var letter = line[at];

            if (char.IsWhiteSpace(letter))
            {
                at++;
            }
            else if (char.IsAsciiDigit(letter) || (letter is '.' or ',' && at + 1 < line.Length && char.IsAsciiDigit(line[at + 1])))
            {
                words.Add(ReadNumber(line, ref at));
            }
            else if (char.IsLetter(letter) || letter == '°')
            {
                var first = at++;

                while (at < line.Length && char.IsLetterOrDigit(line[at]))
                {
                    at++;
                }

                words.Add(new(SumWordKind.Name, line[first..at], first));
            }
            else if (Signs.TryGetValue(letter, out var sign))
            {
                var isPower = sign == '*' && line.AsSpan(at).StartsWith("**");
                words.Add(new(SumWordKind.Sign, isPower ? "^" : sign.ToString(), at));
                at += isPower ? 2 : 1;
            }
            else
            {
                throw new SumMistake($"{(char.IsSurrogate(letter) ? "This" : $"\"{letter}\"")} can't be in a sum.", at);
            }
        }

        words.Add(new(SumWordKind.End, "", line.Length));
        return words;
    }

    private static SumWord ReadNumber(string line, ref int at)
    {
        var start = at;

        if (line[at] == '0' && at + 1 < line.Length && char.ToLowerInvariant(line[at + 1]) is 'x' or 'b' or 'o')
        {
            var digitsPer = char.ToLowerInvariant(line[at + 1]) switch { 'x' => 16, 'b' => 2, _ => 8 };
            return ReadWhole(line, ref at, digitsPer);
        }

        var digits = new List<char>();

        for (; at < line.Length; at++)
        {
            if (char.IsAsciiDigit(line[at]) || line[at] is '.' or ',')
            {
                digits.Add(line[at]);
            }
            else if (line[at] == '_' ? at + 1 == line.Length || !char.IsAsciiDigit(line[at + 1]) : !Gaps.Contains(line[at]) || !IsThousands(line, at + 1))
            {
                break;
            }
        }

        var typed = new string([.. digits]);
        var plain = Plain(typed) ?? throw new SumMistake($"{typed} isn't a number.", start);
        var exponent = ReadExponent(line, ref at);

        try
        {
            var number = Exact.Decimal(plain, exponent);

            // 80k is what people write for 80,000.
            if (at < line.Length && line[at] == 'k' && (at + 1 == line.Length || !char.IsLetterOrDigit(line[at + 1])))
            {
                at++;
                number *= new Exact(1000);
            }

            return new(SumWordKind.Number, line[start..at], start) { Number = number, Note = NoteFor(typed, plain) };
        }
        catch (OverflowException)
        {
            throw new SumMistake("This number is too long to calculate with.", start);
        }
    }

    /// <summary>Reads a number the way source code writes it, such as 0xff.</summary>
    private static SumWord ReadWhole(string line, ref int at, int digitsPer)
    {
        var start = at;
        var number = System.Numerics.BigInteger.Zero;

        for (at += 2; at < line.Length && (char.IsLetterOrDigit(line[at]) || line[at] == '_'); at++)
        {
            if (line[at] == '_')
            {
                continue;
            }

            var digit = char.IsAsciiHexDigit(line[at]) ? Convert.ToInt32(line[at].ToString(), 16) : digitsPer;
            number = digit < digitsPer
                ? (number * digitsPer) + digit
                : throw new SumMistake($"\"{line[at]}\" can't be in a number that starts with {line[start..(start + 2)]}.", at);
        }

        if (at == start + 2)
        {
            throw new SumMistake($"The digits after {line[start..at]} are missing.", start);
        }

        try
        {
            return new(SumWordKind.Number, line[start..at], start) { Number = new(number) };
        }
        catch (OverflowException)
        {
            throw new SumMistake("This number is too long to calculate with.", start);
        }
    }

    /// <summary>Whether three digits come next, and not more.</summary>
    private static bool IsThousands(string line, int at) =>
        at + 3 <= line.Length && !line.AsSpan(at, 3).ContainsAnyExceptInRange('0', '9')
        && (at + 3 == line.Length || !char.IsAsciiDigit(line[at + 3]));

    /// <summary>The same number with a dot, or null when it isn't one.</summary>
    private static string? Plain(string typed)
    {
        var dots = typed.Count(letter => letter == '.');
        var commas = typed.Length - typed.Count(char.IsAsciiDigit) - dots;

        if (dots + commas == 0 || (commas == 0 && dots == 1))
        {
            return typed;
        }

        // The last one of two different ones is the decimal sign: 1,000.50 and 1.000,50.
        if (dots > 0 && commas > 0)
        {
            var isDot = typed.LastIndexOf('.') > typed.LastIndexOf(',');
            var (sign, between) = isDot ? ('.', ',') : (',', '.');
            var end = typed.IndexOf(sign);

            return (isDot ? dots : commas) == 1 && IsGrouped(typed[..end], between)
                ? $"{typed[..end].Replace(between.ToString(), "")}.{typed[(end + 1)..]}"
                : null;
        }

        var only = commas > 0 ? ',' : '.';

        return IsGrouped(typed, only) ? typed.Replace(only.ToString(), "")
            : commas == 1 ? typed.Replace(',', '.')
            : null;
    }

    private static bool IsGrouped(string digits, char between) =>
        digits.Split(between) is [{ Length: > 0 and <= 3 } first, .. var others]
        && first[0] != '0'
        && others.All(group => group.Length == 3);

    /// <summary>1,000 and 1.000 mean something else in another country.</summary>
    private static string? NoteFor(string typed, string plain) =>
        typed.Length <= 12 && typed.Count(letter => letter is '.' or ',') == 1
        && (typed.Contains(',') || (typed.EndsWith("000", StringComparison.Ordinal) && IsGrouped(typed, '.')))
            ? $"Read {typed} as {Exact.Decimal(plain).Write().Text}"
            : null;

    private static int ReadExponent(string line, ref int at)
    {
        if (at >= line.Length || line[at] is not ('e' or 'E'))
        {
            return 0;
        }

        var end = at + 1;

        if (end < line.Length && line[end] is '+' or '-')
        {
            end++;
        }

        var first = end;

        while (end < line.Length && char.IsAsciiDigit(line[end]))
        {
            end++;
        }

        if (end == first)
        {
            return 0;
        }

        // Too long for a number is too long to calculate with as well.
        var exponent = int.TryParse(line.AsSpan(at + 1, end - at - 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var read)
            ? read
            : int.MaxValue;
        at = end;
        return exponent;
    }
}
