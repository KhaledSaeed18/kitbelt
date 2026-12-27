using System.Globalization;

namespace Kitbelt.Tools.Cron;

/// <summary>Says in a sentence when a plan runs.</summary>
internal static class CronWords
{
    // More times than this are easier to understand as a rule.
    private const int MostTimes = 6;

    public static string Of(CronPlan plan)
    {
        var (time, isEveryDay) = Time(plan);
        var days = Days(plan);
        var months = plan.Months.IsAll ? "" : $" in {List(plan.Months.Values, CronUnit.Month.Names!, -1)}";

        // Every 5 minutes is every day anyway. At 09:00 leaves the question open.
        return time + (days.Length > 0 ? days : isEveryDay || months.Length > 0 ? months.Length > 0 && !isEveryDay ? " every day" : "" : " every day") + months;
    }

    private static (string Text, bool IsEveryDay) Time(CronPlan plan)
    {
        var (seconds, minutes, hours) = (plan.Seconds, plan.Minutes, plan.Hours);

        if (hours.Values.Count * minutes.Values.Count * seconds.Values.Count <= MostTimes && hours.Step is null)
        {
            var times = from hour in hours.Values
                        from minute in minutes.Values
                        from second in seconds.Values
                        select plan.HasSeconds && seconds.Values is not [0] ? $"{hour:00}:{minute:00}:{second:00}" : $"{hour:00}:{minute:00}";
            return ($"At {And([.. times])}", false);
        }

        var isFullMinute = seconds.Values is [0];
        var second1 = isFullMinute ? "" : Often(seconds, "second");
        var minute1 = !isFullMinute && minutes.IsAll ? "" : isFullMinute || minutes.Step is null ? Often(minutes, "minute") : $"in every {Ordinal(minutes.Step.Value)} minute";
        var start = second1.Length == 0 ? minute1 : minute1.Length == 0 ? second1 : $"{second1}, {minute1}";

        var hour1 = hours.IsAll ? minutes.IsAll || minutes.Step is not null ? "" : " of every hour"
            : hours.Step is { } step && 24 % step == 0 ? minutes.Values is [0] ? $"every {step} hours" : $", every {step} hours"
            : IsRow(hours.Values) ? $" from {hours.Values[0]:00}:00 to {hours.Values[^1]:00}:59"
            : $" in the {(hours.Values.Count == 1 ? "hour" : "hours")} {And([.. hours.Values.Select(hour => $"{hour:00}:00")])}";

        // At minute 0, every 2 hours is just every 2 hours.
        var text = hour1.StartsWith("every", StringComparison.Ordinal) && isFullMinute ? hour1
            : hour1.StartsWith("every", StringComparison.Ordinal) ? $"{start}, {hour1}" : start + hour1;
        return (char.ToUpperInvariant(text[0]) + text[1..], true);
    }

    private static string Often(CronField field, string unit) =>
        field.IsAll ? $"every {unit}"
        : field.Step is { } step ? $"every {step} {unit}s" + (60 % step == 0 ? "" : $", starting over each {(unit == "minute" ? "hour" : "minute")}")
        : $"at {unit}{(field.Values.Count == 1 ? "" : "s")} {List(field.Values)}";

    private static string Days(CronPlan plan)
    {
        var days = plan.Days.IsAll ? ""
            : plan.Days.Step is { } step ? $" on every {Ordinal(step)} day of the month, starting with the 1st"
            : $" on day{(plan.Days.Values.Count == 1 ? "" : "s")} {List(plan.Days.Values)} of the month";

        // The week starts with Monday here, so that Saturday and Sunday stand together.
        var week = plan.Weekdays.Values.Select(day => day == 0 ? 7 : day).Order().ToList();
        var weekdays = plan.Weekdays.IsAll ? "" : $" on {List(week, [.. CronUnit.Weekday.Names!, CronUnit.Weekday.Names![0]], 0)}";

        return days.Length == 0 || weekdays.Length == 0 ? days + weekdays
            : plan.IsEitherDay ? $"{days}, and also{weekdays}" : $"{days}, but only{weekdays}";
    }

    /// <summary>Such as Monday to Friday, or 1, 15 and 20 to 25.</summary>
    private static string List(IReadOnlyList<int> values, string[]? names = null, int offset = 0)
    {
        var parts = new List<string>();

        for (var i = 0; i < values.Count;)
        {
            var end = i;

            while (end + 1 < values.Count && values[end + 1] == values[end] + 1)
            {
                end++;
            }

            // Two in a row are a list.
            if (end - i < 2)
            {
                end = i;
            }

            parts.Add(end == i ? Name(values[i]) : $"{Name(values[i])} to {Name(values[end])}");
            i = end + 1;
        }

        return And(parts);

        string Name(int value) => names is null ? value.ToString(CultureInfo.InvariantCulture) : names[value + offset];
    }

    private static bool IsRow(IReadOnlyList<int> values) => values.Count > 1 && values[^1] - values[0] == values.Count - 1;

    private static string And(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

    private static string Ordinal(int number) => number + (number % 100 is 11 or 12 or 13 ? "th"
        : (number % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
