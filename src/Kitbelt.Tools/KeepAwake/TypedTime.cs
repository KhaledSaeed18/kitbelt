using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.KeepAwake;

/// <summary>Reads how long to stay awake, such as 45 min, 1h 30m or 1.5 hours.</summary>
internal static partial class TypedTime
{
    private static readonly TimeSpan Longest = TimeSpan.FromDays(7);

    /// <returns>Null when it isn't a time, or not one from a minute to a week.</returns>
    public static BackgroundEnd? Read(string typed)
    {
        var found = Time().Match(typed.Trim());

        if (!found.Success || typed.Trim().Length == 0)
        {
            return null;
        }

        var minutes = Math.Round((Number(found.Groups["hours"]) * 60) + Number(found.Groups["minutes"]));

        return minutes >= 1 && minutes <= Longest.TotalMinutes
            ? new BackgroundEnd(Name((int)minutes)) { After = TimeSpan.FromMinutes(minutes) }
            : null;
    }

    private static double Number(Group group) =>
        group.Success ? double.Parse(group.Value.Replace(',', '.'), CultureInfo.InvariantCulture) : 0;

    private static string Name(int minutes)
    {
        var (hours, rest) = (minutes / 60, minutes % 60);

        return hours == 0 ? Count(rest, "minute")
            : rest == 0 ? Count(hours, "hour")
            : $"{Count(hours, "hour")} {Count(rest, "minute")}";
    }

    private static string Count(int number, string name) => number == 1 ? $"1 {name}" : $"{number} {name}s";

    [GeneratedRegex(
        @"^((?<hours>[0-9]{1,4}([.,][0-9]{1,3})?)\s*(hours?|hrs?|h))?\s*((?<minutes>[0-9]{1,5})\s*(minutes?|mins?|m))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Time();
}
