using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Cron;

/// <summary>When something runs, as a cron expression says it.</summary>
internal sealed partial record CronPlan(CronField Seconds, CronField Minutes, CronField Hours, CronField Days, CronField Months, CronField Weekdays, bool HasSeconds)
{
    // A leap day on a certain weekday comes back after 28 years, and once in a while after 40.
    private const int MostDays = 41 * 366;

    private static readonly Dictionary<string, string> Short = new(StringComparer.OrdinalIgnoreCase)
    {
        ["@yearly"] = "0 0 1 1 *", ["@annually"] = "0 0 1 1 *", ["@monthly"] = "0 0 1 * *", ["@weekly"] = "0 0 * * 0",
        ["@daily"] = "0 0 * * *", ["@midnight"] = "0 0 * * *", ["@hourly"] = "0 * * * *",
    };

    /// <summary>Reads five fields, or six with the seconds in front. A command behind them, as in a crontab, is left out.</summary>
    /// <exception cref="CronMistake">It isn't a cron expression.</exception>
    public static CronPlan Read(string line)
    {
        var words = Words().Matches(line).Select(match => new CronWord(match.Value, match.Index)).ToList();

        if (words.Count > 0 && words[0].Text[0] == '@')
        {
            return Short.TryGetValue(words[0].Text, out var meaning)
                ? Read(meaning)
                : throw new CronMistake($"{words[0].Text} has no times. Kitbelt knows @hourly, @daily, @weekly, @monthly and @yearly.", words[0].Position);
        }

        // Six fields only when the sixth looks like one, because a command can stand there.
        var hasSeconds = words.Count >= 6 && LikeField().IsMatch(words[5].Text);

        if (words.Count < 5)
        {
            throw new CronMistake("A cron expression has five parts: minute, hour, day, month and weekday, such as 0 9 * * 1-5.", line.TrimEnd().Length);
        }

        if (hasSeconds && words.Count == 7 && LikeField().IsMatch(words[6].Text))
        {
            throw new CronMistake("Kitbelt doesn't read a year at the end. Leave it out.", words[6].Position);
        }

        var first = hasSeconds ? 1 : 0;

        // Only Quartz has a ?, and there the week starts with Sunday as 1.
        var isQuartz = words.Take(first + 5).Any(word => word.Text == "?");
        var weekdays = words[first + 4];

        return new(
            hasSeconds ? CronField.Read(words[0], CronUnit.Second) : new([0], false, false, null),
            CronField.Read(words[first], CronUnit.Minute),
            CronField.Read(words[first + 1], CronUnit.Hour),
            CronField.Read(words[first + 2], CronUnit.Day),
            CronField.Read(words[first + 3], CronUnit.Month),
            CronField.Read(isQuartz ? weekdays with { Text = FromQuartz(weekdays) } : weekdays, CronUnit.Weekday),
            hasSeconds)
        {
            IsQuartz = isQuartz && weekdays.Text.Any(char.IsAsciiDigit),
        };
    }

    /// <summary>Whether the numbers of the weekdays were read as Quartz does it.</summary>
    public bool IsQuartz { get; init; }

    /// <summary>Whether the day of the month and the weekday each are enough, which is how cron does it when both are set.</summary>
    public bool IsEitherDay => !Days.StartsWithStar && !Weekdays.StartsWithStar && !Days.IsAll && !Weekdays.IsAll;

    /// <summary>The next times it runs, on the clock of its own time zone.</summary>
    public IEnumerable<DateTime> After(DateTime now)
    {
        for (var i = 0; i < MostDays && now.Date < DateTime.MaxValue.Date.AddDays(-i); i++)
        {
            var day = now.Date.AddDays(i);

            if (!Months.Values.Contains(day.Month) || !IsDay(day))
            {
                continue;
            }

            foreach (var hour in Hours.Values)
            {
                foreach (var minute in Minutes.Values)
                {
                    foreach (var second in Seconds.Values)
                    {
                        if (day.Add(new(hour, minute, second)) is var time && time > now)
                        {
                            yield return time;
                        }
                    }
                }
            }
        }
    }

    private bool IsDay(DateTime day)
    {
        var (isDay, isWeekday) = (Days.Values.Contains(day.Day), Weekdays.Values.Contains((int)day.DayOfWeek));
        return IsEitherDay ? isDay || isWeekday : isDay && isWeekday;
    }

    private static string FromQuartz(CronWord word) => QuartzDay().Replace(word.Text, match => match.Value is [>= '1' and <= '7']
        ? ((char)(match.Value[0] - 1)).ToString()
        : throw new CronMistake("With a ? in it, as in Quartz, weekdays go from 1 for Sunday to 7 for Saturday.", word.Position + match.Index));

    /// <summary>A number that isn't a step.</summary>
    [GeneratedRegex(@"(?<![/0-9])[0-9]+")]
    private static partial Regex QuartzDay();

    [GeneratedRegex(@"\S+")]
    private static partial Regex Words();

    [GeneratedRegex(@"\A(?:[*?]|[0-9]+|(?:MON|TUE|WED|THU|FRI|SAT|SUN)[A-Z]*)(?:[-/,#][0-9A-Z*]+)*L?\z", RegexOptions.IgnoreCase)]
    private static partial Regex LikeField();
}
