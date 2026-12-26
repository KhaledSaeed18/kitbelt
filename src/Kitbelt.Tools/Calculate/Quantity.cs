using System.Collections.Immutable;

namespace Kitbelt.Tools.Calculate;

/// <summary>A number, with what it measures.</summary>
/// <param name="Value">In the smallest units.</param>
/// <param name="Units">What it is shown in, at most one unit of a kind, with its power. A speed has km and h with -1.</param>
internal sealed record Quantity(Exact Value, ImmutableArray<(Unit Unit, int Power)> Units)
{
    private const int MostPower = 9;

    public Quantity(Exact number)
        : this(number, [])
    {
    }

    /// <summary>Whether it was written as a percentage. The value is a part of 1 then.</summary>
    public bool IsPercent { get; init; }

    public bool IsTemperature => Units is [{ Unit.Kind: UnitKind.Temperature }, ..];

    /// <summary>The unit, when there is one without a power.</summary>
    public Unit? OnlyUnit => Units is [{ Power: 1 } only] ? only.Unit : null;

    public static Quantity Of(Exact number, ImmutableArray<(Unit Unit, int Power)> units) =>
        new((number * SizeOf(units)) + ZeroOf(units), units);

    /// <summary>The number in front of the units.</summary>
    public Exact Number => IsPercent ? Value * new Exact(100) : (Value - ZeroOf(Units)) / SizeOf(Units);

    public bool MeasuresTheSame(ImmutableArray<(Unit Unit, int Power)> units) =>
        Units.Length == units.Length
        && Units.All(mine => units.Any(other => other.Unit.Kind == mine.Unit.Kind && other.Power == mine.Power));

    public Quantity Negate() => Units.IsEmpty ? this with { Value = -Value } : Of(-Number, Units);

    /// <summary>Times the other one, or divided by it.</summary>
    /// <exception cref="OverflowException">The powers get too large to mean anything.</exception>
    public Quantity Times(Quantity other, bool isDivided = false)
    {
        var units = Units.ToList();

        foreach (var (unit, power) in other.Units)
        {
            var more = isDivided ? -power : power;
            var at = units.FindIndex(mine => mine.Unit.Kind == unit.Kind);

            if (at < 0)
            {
                units.Add((unit, more));
            }
            else
            {
                units[at] = (units[at].Unit, units[at].Power + more);
            }
        }

        units.RemoveAll(unit => unit.Power == 0);

        return units.Any(unit => Math.Abs(unit.Power) > MostPower)
            ? throw new OverflowException()
            : new(isDivided ? Value / other.Value : Value * other.Value, [.. units]);
    }

    /// <summary>With its unit, such as 12 km/h.</summary>
    public (string Text, bool IsRounded) Write()
    {
        var (number, isRounded) = Number.Write();
        return (IsPercent ? number + "%" : Units.IsEmpty ? number : $"{number} {NameOf(Units)}", isRounded);
    }

    public static string NameOf(ImmutableArray<(Unit Unit, int Power)> units)
    {
        var above = string.Join('·', units.Where(unit => unit.Power > 0).Select(unit => Name(unit.Unit, unit.Power)));
        var below = string.Join('·', units.Where(unit => unit.Power < 0).Select(unit => Name(unit.Unit, -unit.Power)));

        return below.Length == 0 ? above : $"{(above.Length == 0 ? "1" : above)}/{below}";
    }

    private static string Name(Unit unit, int power) => unit.Name + power switch
    {
        1 => "",
        2 => "²",
        3 => "³",
        _ => $"^{power}",
    };

    private static Exact SizeOf(ImmutableArray<(Unit Unit, int Power)> units) =>
        units.Aggregate(Exact.One, (size, unit) => size * unit.Unit.Size.Power(new(unit.Power)));

    private static Exact ZeroOf(ImmutableArray<(Unit Unit, int Power)> units) =>
        units is [{ Power: 1 } only] ? only.Unit.Zero : Exact.Zero;
}
