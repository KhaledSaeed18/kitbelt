using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Bases;

/// <summary>Writes a whole number in every base that code uses.</summary>
public static partial class BaseTool
{
    // Longer ones take long, and nobody reads them.
    private const int MostDigits = 2_000;

    private const string From = "from";
    private const string ByItself = "Decide by itself";
    private const string Binary = "Binary";
    private const string Octal = "Octal";
    private const string Decimal = "Decimal";
    private const string Hex = "Hex";

    private static readonly int[] Sizes = [8, 16, 32, 64];

    public static TextTool Tool { get; } = new()
    {
        Id = "number-bases",
        Command = "bases",
        Name = "Number bases",
        Description = "Binary, octal, decimal and hex",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE8EF",
        OtherWords = ["binary", "hexadecimal", "hex number", "octal", "decimal", "bits"],
        InputHint = "Type a number, such as 255, 0xFF or 0b1010",
        Options = [new(From, "Read it as", ByItself, Binary, Octal, Decimal, Hex)],
        KeepLines = true,
        Fits = text => WithPrefix().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(@"\A\s*-?0([xX][0-9a-fA-F_]+|[bB][01_]+|[oO][0-7_]+)\s*\z")]
    private static partial Regex WithPrefix();

    private static TextResult Run(TextInput input)
    {
        var described = new List<string>();
        var start = 0;

        foreach (var line in input.Text.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                if (Read(line, input.Options[From], out var problem) is not { } number)
                {
                    return new("") { Problem = new(problem, start + line.Length - line.TrimStart().Length) };
                }

                described.Add(Describe(number.Value, number.Digits));
            }

            start += line.Length + 1;
        }

        return described.Count == 0 ? TextResult.Empty
            : new(string.Join("\n\n", described)) { Note = described.Count == 1 ? null : $"{described.Count} numbers" };
    }

    /// <returns>The number, and how many bits its digits stand for when it was written in binary or hex.</returns>
    private static (BigInteger Value, int Digits)? Read(string line, string from, out string problem)
    {
        // What people put between digits to read them, and the letters of a type behind them, as in 0xFFul.
        var text = string.Concat(line.Trim().Where(letter => letter is not (' ' or '_' or '\'' or ',' or '\u00A0' or '\u202F')));
        var isNegative = text.StartsWith('-');
        text = text.TrimStart('-', '+');

        var prefix = text is ['0', 'x' or 'X' or 'b' or 'B' or 'o' or 'O', _, ..] ? char.ToLowerInvariant(text[1])
            : text is ['#', _, ..] ? '#' : '\0';

        // 0b1 is hex without a prefix too, when hex was asked for.
        var numberBase = from switch
        {
            Binary => 2,
            Octal => 8,
            Decimal => 10,
            Hex => 16,
            _ => prefix switch { 'x' or '#' => 16, 'b' => 2, 'o' => 8, _ => text.Any(char.IsAsciiLetter) && !Typed().IsMatch(text) ? 16 : 10 },
        };

        var fits = (numberBase, prefix) is (16, 'x' or '#') or (2, 'b') or (8, 'o');
        var digits = text[(fits ? prefix == '#' ? 1 : 2 : 0)..];
        digits = numberBase == 16 ? digits.TrimEnd('u', 'U', 'l', 'L', 'h') : digits.TrimEnd('u', 'U', 'l', 'L', 'n');
        problem = digits.Contains('.') ? "This only works with whole numbers."
            : digits.Length > MostDigits ? $"This number has more than {MostDigits:N0} digits."
            : numberBase switch
            {
                2 => "A binary number only has 0 and 1.",
                8 => "An octal number only has 0 to 7.",
                10 => "This isn't a number.",
                _ => "This isn't a number. Hex has 0 to 9 and A to F.",
            };

        if (digits.Length is 0 or > MostDigits || !digits.All(digit => char.IsAsciiHexDigit(digit) && Convert.ToInt32(digit.ToString(), 16) < numberBase))
        {
            return null;
        }

        var value = numberBase == 10
            ? BigInteger.Parse(digits, CultureInfo.InvariantCulture)
            : digits.Aggregate(BigInteger.Zero, (sum, digit) => (sum * numberBase) + Convert.ToInt32(digit.ToString(), 16));

        return (isNegative ? -value : value, isNegative ? 0 : numberBase switch { 2 => digits.Length, 16 => digits.Length * 4, _ => 0 });
    }

    [GeneratedRegex(@"\A[0-9]+[uUlLn]+\z")]
    private static partial Regex Typed();

    private static string Describe(BigInteger number, int digits)
    {
        var size = BigInteger.Abs(number);
        var sign = number.Sign < 0 ? "-" : "";
        var bits = Write(size, 1);
        var lines = new List<(string Name, string Value)>
        {
            ("Decimal", sign + InGroups(size.ToString(CultureInfo.InvariantCulture), 3, ',')),
            ("Hex", $"{sign}0x{Write(size, 4)}"),
            ("Binary", $"{sign}0b{InGroups(bits, 4, '_')}"),
            ("Octal", $"{sign}0o{Write(size, 3)}"),
        };

        if (number.Sign < 0)
        {
            // How it stands in the memory, in the smallest type that can hold it.
            if (Sizes.FirstOrDefault(count => size <= BigInteger.One << (count - 1)) is var count and > 0)
            {
                lines.Add(($"As {count} bits", "0x" + Write((BigInteger.One << count) + number, 4).PadLeft(count / 4, '0')));
            }
        }
        else
        {
            lines.Add(("Bits", bits.Length.ToString(CultureInfo.InvariantCulture)));

            // FFFFFFFF from a debugger is often a -1.
            if (Sizes.Contains(digits) && bits.Length == digits)
            {
                lines.Add(($"Signed, {digits} bits", InGroups((number - (BigInteger.One << digits)).ToString(CultureInfo.InvariantCulture)[1..], 3, ',').Insert(0, "-")));
            }

            if (number > 32 && number <= 0x10FFFF && Rune.TryCreate((int)number, out var rune)
                && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.OtherNotAssigned or UnicodeCategory.PrivateUse or UnicodeCategory.Format))
            {
                lines.Add(("Character", $"{rune}  U+{rune.Value:X4}"));
            }
        }

        var width = lines.Max(line => line.Name.Length) + 2;
        return string.Join('\n', lines.Select(line => line.Name.PadRight(width) + line.Value));
    }

    /// <summary>In base 2, 8 or 16, without a zero in front.</summary>
    /// <param name="bitsOfDigit">1, 3 or 4.</param>
    private static string Write(BigInteger number, int bitsOfDigit)
    {
        var digits = new Stack<char>();

        do
        {
            digits.Push("0123456789ABCDEF"[(int)(number & ((1 << bitsOfDigit) - 1))]);
            number >>= bitsOfDigit;
        }
        while (!number.IsZero);

        return new([.. digits]);
    }

    private static string InGroups(string digits, int size, char between)
    {
        var first = digits.Length % size;
        var groups = digits.Skip(first).Chunk(size).Select(group => new string(group));
        return string.Join(between, first > 0 ? groups.Prepend(digits[..first]) : groups);
    }
}
