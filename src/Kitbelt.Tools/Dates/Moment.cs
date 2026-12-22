using System.Globalization;

namespace Kitbelt.Tools.Dates;

/// <summary>A point in time, exact to a billionth of a second. The types of .NET only keep 100 of those.</summary>
/// <param name="Seconds">Since the start of 1970 in UTC.</param>
/// <param name="Nanoseconds">What comes on top, from 0 to 999,999,999.</param>
internal readonly record struct Moment(long Seconds, int Nanoseconds)
{
    public const int Second = 1_000_000_000;

    private static readonly long First = DateTimeOffset.MinValue.ToUnixTimeSeconds();
    private static readonly long Last = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    /// <summary>Whether it is in the years 1 to 9999. Other dates don't fit into the types of .NET.</summary>
    public bool IsInRange => IsDate(Seconds);

    public static Moment FromNanoseconds(decimal nanoseconds)
    {
        var seconds = decimal.Floor(nanoseconds / Second);
        return new Moment((long)seconds, (int)(nanoseconds - (seconds * Second)));
    }

    private static bool IsDate(long seconds) => seconds >= First && seconds <= Last;

    public DateTimeOffset In(TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(Seconds), zone);

    public string ToMilliseconds() =>
        ((Seconds * 1000) + (Nanoseconds / 1_000_000)).ToString(CultureInfo.InvariantCulture);

    /// <summary>As in ISO 8601, with a part of a second only when there is one.</summary>
    public string ToIso(TimeZoneInfo zone)
    {
        var date = In(zone);

        // The last hours of the year 9999 are already in the year 10000 further east.
        if (!IsDate(Seconds + (long)zone.GetUtcOffset(date.UtcDateTime).TotalSeconds))
        {
            return "Out of range";
        }

        var part = Nanoseconds == 0
            ? ""
            : "." + Nanoseconds.ToString("000000000", CultureInfo.InvariantCulture).TrimEnd('0');
        var offset = zone == TimeZoneInfo.Utc ? "Z" : date.ToString("zzz", CultureInfo.InvariantCulture);

        return date.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + part + offset;
    }

    /// <summary>How long ago it was or how long it takes until then, such as "3 days ago".</summary>
    public string From(Moment now)
    {
        var seconds = Seconds - now.Seconds;
        var (count, unit) = Math.Abs(seconds) switch
        {
            < 60 and var length => (length, "second"),
            < 3600 and var length => (length / 60, "minute"),
            < 2 * 86_400 and var length => (length / 3600, "hour"),
            var length => MonthsTo(now) switch
            {
                < 2 => (length / 86_400, "day"),
                < 24 and var months => (months, "month"),
                var months => (months / 12, "year"),
            },
        };
        var text = $"{count.ToString(CultureInfo.InvariantCulture)} {unit}{(count == 1 ? "" : "s")}";

        return seconds == 0 ? "now" : seconds < 0 ? $"{text} ago" : $"in {text}";
    }

    /// <summary>Whole months on the calendar, because they aren't equally long.</summary>
    private long MonthsTo(Moment other)
    {
        var first = DateTimeOffset.FromUnixTimeSeconds(Math.Min(Seconds, other.Seconds));
        var last = DateTimeOffset.FromUnixTimeSeconds(Math.Max(Seconds, other.Seconds));
        var months = ((last.Year - first.Year) * 12) + last.Month - first.Month;

        return first.AddMonths(months) > last ? months - 1 : months;
    }
}
