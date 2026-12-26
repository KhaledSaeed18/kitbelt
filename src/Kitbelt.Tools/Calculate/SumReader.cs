using System.Collections.Immutable;

namespace Kitbelt.Tools.Calculate;

/// <param name="Text">With its unit, unless the sum names the one it wants.</param>
/// <param name="Note">What had to be guessed, or another way to say it, in a few words.</param>
/// <param name="IsSum">Whether something was calculated. A number alone or a date is not a sum.</param>
internal sealed record SumResult(Quantity Quantity, string Text, string? Note, bool IsSum);

/// <summary>Calculates one line. It reads from left to right, and calls itself for what is in brackets.</summary>
/// <param name="above">All results above, added up. It is only asked for when the line has the word sum.</param>
internal sealed class SumReader(Func<Quantity> above)
{
    private const int LongestLine = 10_000;
    private const int MostInside = 100;

    private static readonly Dictionary<string, Func<Exact, Exact>> Functions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = number => number.Root(),
        ["abs"] = number => number.IsNegative ? -number : number,
        ["round"] = number => number.Round(),
        ["floor"] = number => number.Floor(),
        ["ceil"] = number => -(-number).Floor(),
        ["ln"] = number => number.Through(Math.Log),
        ["log2"] = number => number.Through(Math.Log2),
        ["log10"] = number => number.Through(Math.Log10),
    };

    // Two units in one word.
    private static readonly Dictionary<string, (string Above, string Below)> Speeds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["kbps"] = ("kbit", "s"), ["Mbps"] = ("Mbit", "s"), ["Gbps"] = ("Gbit", "s"), ["kmh"] = ("km", "h"), ["mph"] = ("mi", "h"),
    };

    private List<SumWord> _words = [];
    private int _next;
    private int _inside;
    private bool _isSum;
    private bool _hasRem;

    private SumWord Next => _words[_next];

    /// <exception cref="SumMistake">It isn't a sum.</exception>
    public SumResult Read(string line, int start = 0)
    {
        if (line.Length > LongestLine)
        {
            throw new SumMistake("This line is too long for a sum.", start);
        }

        _words = SumWord.ReadAll(line, start);
        (_next, _inside, _isSum, _hasRem) = (0, 0, false, false);

        var result = Sum();
        var target = Next.Kind == SumWordKind.Name && Next.Text.ToLowerInvariant() is "in" or "to" ? Target(result) : null;

        // People type it out of habit.
        if (IsSign("=") && _words[_next + 1].Kind == SumWordKind.End)
        {
            _next++;
        }

        if (Next.Kind != SumWordKind.End)
        {
            throw new SumMistake(
                Next.Kind == SumWordKind.Name ? Unknown(Next.Text)
                    : IsSign(")") ? "This bracket was never opened."
                    : "A sign such as + is missing here.",
                Next.At);
        }

        var shown = target ?? result;
        var (text, isRounded) = target is null ? shown.Write() : shown.Number.Write();
        var guessed = _words.Select(word => word.Note).FirstOrDefault(note => note is not null);

        return new(shown, text, guessed ?? OtherWay(shown) ?? (_hasRem ? "1 rem is 16 px" : null) ?? (isRounded ? "Rounded" : null), _isSum);
    }

    /// <summary>Adds two results, with a percentage as people mean it: 100 + 15% is 115.</summary>
    /// <exception cref="SumMistake">They don't measure the same.</exception>
    public static Quantity Add(Quantity first, Quantity second, int at)
    {
        if (second.IsPercent && !first.IsPercent)
        {
            return first.IsTemperature ? throw OnlyConverts(at) : first with { Value = first.Value * (Exact.One + second.Value) };
        }

        if (first.IsTemperature || second.IsTemperature)
        {
            throw OnlyConverts(at);
        }

        if (!first.MeasuresTheSame(second.Units))
        {
            throw new SumMistake(
                first.Units.IsEmpty || second.Units.IsEmpty
                    ? $"One has the unit {Quantity.NameOf(first.Units.IsEmpty ? second.Units : first.Units)}, and the other has none."
                    : $"{Quantity.NameOf(first.Units)} and {Quantity.NameOf(second.Units)} can't be added up.",
                at);
        }

        return Checked(() => first with { Value = first.Value + second.Value, IsPercent = first.IsPercent && second.IsPercent }, at);
    }

    /// <summary>What is after "in": a unit, or %.</summary>
    private Quantity Target(Quantity result)
    {
        var at = Next.At;
        _next++;
        _isSum = true;

        if (IsSign("%"))
        {
            _next++;
            return result.Units.IsEmpty ? result with { IsPercent = true } : throw new SumMistake($"{Quantity.NameOf(result.Units)} can't be shown in %.", at);
        }

        if (Next.Kind != SumWordKind.Name)
        {
            throw new SumMistake("Name a unit here, such as MB.", Next.At);
        }

        var name = Next;
        var units = Units() ?? throw new SumMistake(Unknown(name.Text), name.At);

        return result.MeasuresTheSame(units) ? result with { Units = units, IsPercent = false }
            : throw new SumMistake(
                result.Units.IsEmpty ? $"A number without a unit can't be shown in {Quantity.NameOf(units)}."
                    : $"{Quantity.NameOf(result.Units)} can't be shown in {Quantity.NameOf(units)}.",
                name.At);
    }

    private Quantity Sum()
    {
        var result = Product();

        while (IsSign("+") || IsSign("-"))
        {
            // 2026-12-27 is a date for most people. With a space it is a sum.
            _isSum |= IsSign("+") || _words[_next + 1].At > Next.At + 1;

            var (isMinus, at) = (IsSign("-"), Next.At);
            _next++;
            var second = Product();
            result = Add(result, isMinus ? second.Negate() : second, at);
        }

        return result;
    }

    private Quantity Product()
    {
        var result = Signed();

        while (true)
        {
            var sign = Next;
            var isName = sign.Kind == SumWordKind.Name;

            if (IsSign("*") || (isName && sign.Text is "x" or "X" or "of"))
            {
                _next++;
                _isSum = true;
                result = Times(result, Signed(), sign.At);
            }
            else if (IsSign("/"))
            {
                _next++;
                _isSum |= Next.At > sign.At + 1;
                result = Times(result, Signed(), sign.At, isDivided: true);
            }
            else if (IsSign("%") || (isName && sign.Text == "mod"))
            {
                _next++;
                _isSum = true;
                var second = Signed();

                result = result.Units.IsEmpty && second.Units.IsEmpty
                    ? new(Checked(() => result.Value % second.Value, sign.At))
                    : throw new SumMistake("What is left of a division only works without units.", sign.At);
            }
            else if (IsSign("(") || (isName && (Functions.ContainsKey(sign.Text) || IsPi(sign.Text))))
            {
                // 2(3 + 4) and 2 pi.
                _isSum = true;
                result = Times(result, Signed(), sign.At);
            }
            else
            {
                return result;
            }
        }
    }

    private static Quantity Times(Quantity first, Quantity second, int at, bool isDivided = false) =>
        first.IsTemperature || second.IsTemperature ? throw OnlyConverts(at) : Checked(() => first.Times(second, isDivided), at);

    private Quantity Signed()
    {
        if (!IsSign("-") && !IsSign("+"))
        {
            return Power();
        }

        var isMinus = IsSign("-");
        _next++;

        return Inside(() => isMinus ? Signed().Negate() : Signed());
    }

    /// <summary>It comes before a minus in front of it, so -2^2 is -4, as in mathematics.</summary>
    private Quantity Power()
    {
        var result = Percent();

        if (!IsSign("^"))
        {
            return result;
        }

        var at = Next.At;
        _next++;
        _isSum = true;
        var exponent = Inside(Signed);

        return result.Units.IsEmpty && exponent.Units.IsEmpty
            ? new(Checked(() => result.Value.Power(exponent.Value), at))
            : throw new SumMistake("A power only works without units.", at);
    }

    private Quantity Percent()
    {
        var result = Single();

        // 10 % 3 is what is left of a division, as in source code.
        if (!IsSign("%") || StartsValue(_words[_next + 1]))
        {
            return result;
        }

        if (!result.Units.IsEmpty)
        {
            throw new SumMistake("A percentage can't have a unit.", Next.At);
        }

        _next++;
        return new(result.Value / new Exact(100)) { IsPercent = true };
    }

    private Quantity Single()
    {
        var word = Next;

        if (word.Kind == SumWordKind.Number)
        {
            _next++;
            return Measured(word.Number!);
        }

        if (IsSign("("))
        {
            return Bracket();
        }

        if (word.Kind != SumWordKind.Name)
        {
            throw new SumMistake(word.Kind == SumWordKind.End ? "Something is missing at the end." : "A number is missing here.", word.At);
        }

        _next++;

        if (IsPi(word.Text))
        {
            return new(Exact.Pi);
        }

        if (word.Text.ToLowerInvariant() is "sum" or "total")
        {
            _isSum = true;
            return above();
        }

        if (!Functions.TryGetValue(word.Text, out var function))
        {
            throw new SumMistake(Unknown(word.Text), word.At);
        }

        _isSum = true;

        if (!IsSign("("))
        {
            throw new SumMistake($"Put the number in brackets, such as {word.Text}(2).", Next.At);
        }

        var value = Bracket(takesUnit: false);

        // 3.6 hours can be rounded, but there is no logarithm of a time.
        return value.Units.IsEmpty ? new(Checked(() => function(value.Value), word.At))
            : word.Text.ToLowerInvariant() is "abs" or "round" or "floor" or "ceil"
                ? Checked(() => Quantity.Of(function(value.Number), value.Units), word.At)
                : throw new SumMistake($"{word.Text} only works without units.", word.At);
    }

    private Quantity Bracket(bool takesUnit = true)
    {
        var start = Next.At;
        _next++;
        var result = Inside(Sum);

        if (!IsSign(")"))
        {
            throw Next.Kind == SumWordKind.End ? new("This bracket is never closed.", start)
                : new SumMistake(Next.Kind == SumWordKind.Name ? Unknown(Next.Text) : "A sign such as + is missing here.", Next.At);
        }

        _next++;
        return takesUnit && result is { Units.IsEmpty: true, IsPercent: false } ? Measured(result.Value) : result;
    }

    /// <summary>A number with the units behind it, also with more than one, such as 1 h 30 min.</summary>
    private Quantity Measured(Exact number)
    {
        if (Units() is not { } units)
        {
            return new(number);
        }

        var result = Quantity.Of(number, units);

        while (result.OnlyUnit is { Kind: UnitKind.Time or UnitKind.Length or UnitKind.Weight } first && Next.Kind == SumWordKind.Number)
        {
            var before = _next++;

            if (Units() is not [{ Power: 1 } more] || more.Unit.Kind != first.Kind)
            {
                _next = before;
                break;
            }

            result = result with { Value = result.Value + (_words[before].Number! * more.Unit.Size) };
            _isSum = true;
        }

        return result;
    }

    /// <summary>The units that come next, such as MB or km/h, or null when there are none.</summary>
    private ImmutableArray<(Unit Unit, int Power)>? Units()
    {
        if (Next.Kind != SumWordKind.Name)
        {
            return null;
        }

        if (Speeds.TryGetValue(Next.Text, out var speed))
        {
            _next++;
            return [(Unit.Find(speed.Above)!, 1), (Unit.Find(speed.Below)!, -1)];
        }

        // "in" is an inch, but not in front of a unit.
        if (Unit.Find(Next.Text) is not { } unit || (unit == Unit.Inches && Next.Text == "in" && !IsInch()))
        {
            return null;
        }

        _hasRem |= unit == Unit.Rem;
        _next++;

        if (!IsSign("/") || _words[_next + 1] is not { Kind: SumWordKind.Name } name || Unit.Find(name.Text) is not { } below || below.Kind == unit.Kind)
        {
            return [(unit, 1)];
        }

        _next += 2;
        return [(unit, 1), (below, -1)];
    }

    private bool IsInch()
    {
        var after = _words[_next + 1];
        var isTarget = _next > 0 && _words[_next - 1] is { Kind: SumWordKind.Name, Text: "in" or "to" };

        return isTarget || !(after is { Kind: SumWordKind.Sign, Text: "%" }
            || (after.Kind == SumWordKind.Name && after.Text != "in" && (Unit.Find(after.Text) is not null || Speeds.ContainsKey(after.Text))));
    }

    /// <summary>The same result in another unit that people may have meant, or can picture better.</summary>
    private static string? OtherWay(Quantity result)
    {
        if (result.OnlyUnit is not { } unit)
        {
            return null;
        }

        if (unit.Other is { } other)
        {
            return $"{(result.Value / other.Size).Write(2)} {other.Name}";
        }

        if (unit.Kind != UnitKind.Time || !result.Value.IsWhole || result.Value.IsNegative)
        {
            return null;
        }

        var parts = new List<string>();
        var rest = result.Value;

        foreach (var part in (Unit[])[Unit.Days, Unit.Hours, Unit.Minutes, Unit.Seconds])
        {
            var many = (rest / part.Size).Floor();
            rest -= many * part.Size;

            if (!many.IsZero)
            {
                parts.Add($"{many.Write().Text} {part.Name}");
            }
        }

        return parts.Count > 1 ? string.Join(' ', parts) : null;
    }

    private bool IsSign(string sign) => Next.Kind == SumWordKind.Sign && Next.Text == sign;

    private static bool IsPi(string name) => name.ToLowerInvariant() is "pi" or "π";

    private static bool StartsValue(SumWord word) =>
        word.Kind == SumWordKind.Number || word is { Kind: SumWordKind.Sign, Text: "(" }
        || (word.Kind == SumWordKind.Name && (IsPi(word.Text) || Functions.ContainsKey(word.Text)));

    private T Inside<T>(Func<T> read)
    {
        if (++_inside > MostInside)
        {
            throw new SumMistake("There is too much inside each other here.", Next.At);
        }

        var result = read();
        _inside--;
        return result;
    }

    private static T Checked<T>(Func<T> calculate, int at)
    {
        try
        {
            return calculate();
        }
        catch (DivideByZeroException)
        {
            throw new SumMistake("Nothing can be divided by 0.", at);
        }
        catch (OverflowException)
        {
            throw new SumMistake("The result is too long to calculate with.", at);
        }
        catch (ArithmeticException)
        {
            throw new SumMistake("This has no result.", at);
        }
    }

    private static string Unknown(string name) => $"\"{(name.Length > 30 ? name[..30] + "…" : name)}\" isn't a unit or a word that Kitbelt can calculate with.";

    private static SumMistake OnlyConverts(int at) => new("Temperatures can only be converted, as in 20 °C in °F.", at);
}
