using System.Globalization;

namespace Kitbelt.Tools.Cron;

/// <summary>Why a cron expression can't be read.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class CronMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <param name="Values">When it runs, in order.</param>
/// <param name="IsAll">Whether it is every value there is.</param>
/// <param name="StartsWithStar">Days of the month and of the week only both count when neither starts with a star.</param>
/// <param name="Step">The 5 in */5.</param>
internal sealed record CronField(IReadOnlyList<int> Values, bool IsAll, bool StartsWithStar, int? Step)
{
    public static CronField Read(CronWord word, CronUnit unit)
    {
        var values = new SortedSet<int>();
        var at = word.Position;

        foreach (var part in word.Text.Split(','))
        {
            var (range, step) = part.Split('/') switch
            {
                [var whole] => (whole, 1),
                [var whole, var typed] when int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0 => (whole, number),
                _ => throw new CronMistake("After a / comes one number, such as */15.", at),
            };

            var (first, last) = range is "*" or "?" ? (unit.First, unit.Last)
                : range.Split('-') is [var from, var to] ? (Number(from, unit, at), Number(to, unit, at, isEnd: true))
                // 5/15 starts at 5 and goes on to the end.
                : (Number(range, unit, at), part.Contains('/') ? unit.Last : Number(range, unit, at));

            if (first > last)
            {
                throw new CronMistake($"{range} goes backwards. Write it as two parts with a comma.", at);
            }

            for (var value = first; value <= last; value += step)
            {
                // Sunday is both 0 and 7.
                values.Add(unit == CronUnit.Weekday && value == 7 ? 0 : value);
            }

            at += part.Length + 1;
        }

        var isAll = values.Count == unit.Count;
        return new([.. values], isAll, word.Text[0] is '*' or '?', !isAll && word.Text.StartsWith("*/", StringComparison.Ordinal) && !word.Text.Contains(',') ? int.Parse(word.Text[2..], CultureInfo.InvariantCulture) : null);
    }

    private static int Number(string text, CronUnit unit, int position, bool isEnd = false)
    {
        var name = unit.Names is null || text.Length < 3 ? -1
            : Array.FindIndex(unit.Names, one => one.StartsWith(text, StringComparison.OrdinalIgnoreCase));

        if (name >= 0)
        {
            var value = name + (unit == CronUnit.Month ? 1 : 0);
            return isEnd && unit == CronUnit.Weekday && value == 0 ? 7 : value;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            throw new CronMistake(
                text.Length > 0 && text.AsSpan().ContainsAny("LW#")
                    ? "L, W and # only work in some programs, and Kitbelt doesn't read them."
                    : $"{(text.Length == 0 ? "Something is missing here" : $"{text} isn't {unit.Article}")}. {unit.Help}",
                position);
        }

        return number >= unit.First && number <= unit.Last ? (isEnd && unit == CronUnit.Weekday && number == 0 ? 7 : number)
            : throw new CronMistake($"There is no {unit.Name} {number}. {unit.Help}", position);
    }
}

/// <param name="Count">How many different ones there are.</param>
internal sealed record CronUnit(string Name, string Article, int First, int Last, int Count, string Help, string[]? Names = null)
{
    public static readonly CronUnit Second = new("second", "a second", 0, 59, 60, "Seconds go from 0 to 59.");
    public static readonly CronUnit Minute = new("minute", "a minute", 0, 59, 60, "Minutes go from 0 to 59.");
    public static readonly CronUnit Hour = new("hour", "an hour", 0, 23, 24, "Hours go from 0 to 23.");
    public static readonly CronUnit Day = new("day", "a day of the month", 1, 31, 31, "Days go from 1 to 31.");

    public static readonly CronUnit Month = new(
        "month", "a month", 1, 12, 12, "Months go from 1 to 12, or from JAN to DEC.",
        [.. CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12)]);

    public static readonly CronUnit Weekday = new(
        "weekday", "a weekday", 0, 7, 7, "Weekdays go from 0 to 7, where both are Sunday, or from SUN to SAT.",
        CultureInfo.InvariantCulture.DateTimeFormat.DayNames);
}

internal readonly record struct CronWord(string Text, int Position);
