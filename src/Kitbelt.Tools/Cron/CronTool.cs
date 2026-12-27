using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;

namespace Kitbelt.Tools.Cron;

/// <summary>Says when a cron expression runs, in words and with the next times.</summary>
public static partial class CronTool
{
    private const int Shown = 10;

    public static TextTool Tool { get; } = new()
    {
        Id = "cron",
        Name = "Cron",
        Description = "See when a cron expression runs",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE823",
        OtherWords = ["crontab", "schedule", "cron expression", "recurring"],
        InputHint = "Type a cron expression, such as 0 9 * * 1-5",
        Field = new("zone", "Time zone", "The time zone where it runs, such as UTC. Yours without it"),
        Fits = text => LooksLikeCron().IsMatch(text),
        Run = input =>
        {
            TimeZoneInfo.ClearCachedData();
            return Run(input, DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        },
    };

    /// <summary>Five or six fields, and one of them is a star.</summary>
    [GeneratedRegex(@"\A\s*(?=\S*[0-9*])(?=[^\n]*(?:\A|\s)\*(?:/[0-9]+)?(?:\s|\z))(?:[0-9*?/,-]+[ \t]+){2,3}(?:[0-9A-Za-z*?/,-]+[ \t]+){2}[0-9A-Za-z*?/,#-]+\s*\z")]
    private static partial Regex LooksLikeCron();

    internal static TextResult Run(TextInput input, DateTimeOffset now, TimeZoneInfo local)
    {
        Zone? zone = null;

        if (!string.IsNullOrWhiteSpace(input.Field) && (zone = Zone.Find(input.Field)) is null)
        {
            return new("") { Problem = new("No time zone has this name. Try a big city nearby, or an offset such as +09:00.", 0, InField: true) };
        }

        var plans = new List<(string Line, CronPlan Plan)>();
        var start = 0;

        foreach (var line in input.Text.Split('\n'))
        {
            // A crontab also has comments, and lines that set something.
            if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#') && !Setting().IsMatch(line))
            {
                try
                {
                    plans.Add((line.Trim(), CronPlan.Read(line)));
                }
                catch (CronMistake mistake)
                {
                    return new("") { Problem = new(mistake.Message, start + mistake.Position) };
                }
            }

            start += line.Length + 1;
        }

        if (plans is [var (_, only)])
        {
            var times = Next(only, zone?.Info ?? local, now).Take(Shown).ToList();

            // Once above the times, because on every line it would take a second one.
            var head = zone is null || times.Count == 0 ? "" : $"{"There".PadRight(Clock(times[0], only).Length)}   Your time\n";

            return new($"{CronWords.Of(only)}\n\n{head}{(times.Count == 0 ? "No month that it names has such a day." : string.Join('\n', times.Select(time => Write(time, only, zone, local))))}")
            {
                Note = times.Count == 0 ? "Never runs" : only.IsQuartz ? "Sunday is 1, as in Quartz" : zone is null ? "In your time" : $"In {zone.Name}",
                IsNo = times.Count == 0,
            };
        }

        return plans.Count == 0 ? TextResult.Empty : new(string.Join("\n\n", plans.Select(plan =>
        {
            var next = Next(plan.Plan, zone?.Info ?? local, now).Cast<DateTimeOffset?>().FirstOrDefault();
            return $"{plan.Line}\n  {CronWords.Of(plan.Plan)}\n  {(next is { } time ? $"Next: {Write(time, plan.Plan, zone, local)}{(zone is null ? "" : " your time")}" : "Never runs")}";
        })))
        {
            Note = $"{plans.Count} lines",
        };
    }

    [GeneratedRegex(@"\A\s*\w+\s*=")]
    private static partial Regex Setting();

    private static IEnumerable<DateTimeOffset> Next(CronPlan plan, TimeZoneInfo zone, DateTimeOffset now) =>
        plan.After(TimeZoneInfo.ConvertTime(now, zone).DateTime)
            // When the clock is set forward, some times don't exist on that day.
            .Where(time => !zone.IsInvalidTime(time))
            .Select(time => new DateTimeOffset(time, zone.IsAmbiguousTime(time) ? zone.GetAmbiguousTimeOffsets(time).Max() : zone.GetUtcOffset(time)));

    private static string Write(DateTimeOffset time, CronPlan plan, Zone? zone, TimeZoneInfo local) =>
        zone is null ? Clock(time, plan) : $"{Clock(time, plan)}   {Clock(TimeZoneInfo.ConvertTime(time, local), plan)}";

    private static string Clock(DateTimeOffset time, CronPlan plan) =>
        time.ToString(plan.HasSeconds ? "ddd yyyy-MM-dd HH:mm:ss" : "ddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
