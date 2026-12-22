using System.Globalization;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Dates;

/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class DateMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <param name="Note">What had to be guessed, in a few words.</param>
internal sealed record ReadDate(Moment Moment, string? Note);

/// <summary>Reads dates the way programs and people write them.</summary>
/// <param name="now">What "now" means, and which day a time without a date is on.</param>
/// <param name="zone">The time zone of dates that don't say one.</param>
/// <param name="isDayFirst">Whether 3/4 is the third of April.</param>
internal sealed partial class DateReader(Moment now, TimeZoneInfo zone, bool isDayFirst)
{
    // Longer than any date with its time zone. Looking for dates in a huge line would take seconds.
    private const int MaxLength = 300;

    private const string Months = "jan(uary)?|feb(ruary)?|mar(ch)?|apr(il)?|may|june?|july?|aug(ust)?"
        + "|sep(t(ember)?)?|oct(ober)?|nov(ember)?|dec(ember)?";

    // JSON, logs and source code put these around a date.
    private const string Around = "\"'`,;[]<>";

    /// <exception cref="DateMistake">It isn't a date.</exception>
    public ReadDate Read(string text)
    {
        if (text.Trim() is { Length: > MaxLength })
        {
            throw new DateMistake("This line is too long for a date.", 0);
        }

        // Every part that is understood becomes spaces. So the rest keeps its place, for the mistakes.
        var line = new Line(string.Concat(text.Select((letter, at) =>
            Around.Contains(letter) && !IsDecimalComma(text, at) ? ' ' : letter)));

        if (line.Rest.Equals("now", StringComparison.OrdinalIgnoreCase))
        {
            return new ReadDate(now, null);
        }

        if (line.Take(UnixTime()) is { } unix)
        {
            return FromUnixTime(unix);
        }

        line.Take(InBrackets());
        line.Take(Weekday());

        var (day, dayNote) = ReadDay(line);
        var fromToday = day is null ? ReadDayFromToday(line) : null;
        var time = ReadTime(line, hasDay: day is not null || fromToday is not null);
        day ??= fromToday is null ? ReadDayAndLateYear(line) : null;

        if (day is null && time is null && fromToday is null)
        {
            throw new DateMistake("This isn't a date or a Unix time that Kitbelt knows.", line.Start);
        }

        var from = ReadZone(line) ?? zone;
        var ticks = (day ?? now.In(from).Date.AddDays(fromToday ?? 0)).Ticks + (time?.Time.Ticks ?? 0);

        if (ticks <= DateTime.MaxValue.Ticks)
        {
            var (offset, clockNote) = OffsetOf(new DateTime(ticks), from);
            var seconds = (ticks - offset.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond;
            var moment = new Moment(seconds, time?.Part ?? 0);

            if (moment.IsInRange)
            {
                return new ReadDate(moment, clockNote ?? dayNote);
            }
        }

        throw new DateMistake("This date is out of range. The years 1 to 9999 work.", 0);
    }

    /// <summary>Whether it is the comma in 12:00:00,5. In "Dec 20,2026" it is an ordinary one.</summary>
    private static bool IsDecimalComma(string text, int at) =>
        text[at] == ',' && at + 1 < text.Length && char.IsAsciiDigit(text[at + 1]) && BeforeDecimalComma().IsMatch(text.AsSpan(0, at));

    /// <summary>The length tells the unit: 10 digits are seconds, 13 milliseconds, and so on.</summary>
    private static ReadDate FromUnixTime(Match match)
    {
        var digits = match.Groups["whole"].Length;
        var (size, note) = match.Groups["whole"].Value.TrimStart('0').Length switch
        {
            <= 11 => (1_000_000_000m, "Read as seconds"),
            <= 14 => (1_000_000m, "Read as milliseconds"),
            <= 17 => (1_000m, "Read as microseconds"),
            _ => (1m, "Read as nanoseconds"),
        };

        // No date is further away than 20 digits, and decimal can't hold many more.
        if (digits <= 20
            && decimal.TryParse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && Moment.FromNanoseconds(number * size) is { IsInRange: true } moment)
        {
            // Who meant a date gets one in 1976, so the note says why.
            return new ReadDate(moment, DateAndTime().IsMatch(match.Value) ? $"{note}, not as a date" : note);
        }

        throw new DateMistake("This number is too long for a Unix time.", match.Index);
    }

    private (DateTime? Day, string? Note) ReadDay(Line line)
    {
        if ((line.Take(YearFirst()) ?? line.Take(Compact())) is { } date)
        {
            return (ToDay(date, Number(date, "year"), Number(date, "month"), Number(date, "day")), null);
        }

        if ((line.Take(DayAndMonthName()) ?? line.Take(MonthNameAndDay())) is { } named)
        {
            return (ToDay(named, YearOf(named), MonthOf(named), Number(named, "day")), null);
        }

        if (line.Take(YearLast()) is not { } numbers)
        {
            return (null, null);
        }

        var (first, second, year) = (Number(numbers, "first"), Number(numbers, "second"), YearOf(numbers));
        var isClear = first > 12 || second > 12 || first == second || numbers.Groups["mark"].Value == ".";
        var dayFirst = numbers.Groups["mark"].Value == "." || (isClear ? first > 12 : isDayFirst);

        return (
            dayFirst ? ToDay(numbers, year, second, first) : ToDay(numbers, year, first, second),
            isClear ? null : dayFirst ? "Read as day, month" : "Read as month, day");
    }

    /// <summary>How many days after today, for the words that mean the same everywhere.</summary>
    private static int? ReadDayFromToday(Line line) =>
        line.Take(FromToday())?.Value.ToUpperInvariant() switch
        {
            "YESTERDAY" => -1,
            "TODAY" => 0,
            "TOMORROW" => 1,
            _ => null,
        };

    /// <summary>Git writes "Dec 20 12:00:00 2026", and without a year it is this one.</summary>
    private DateTime? ReadDayAndLateYear(Line line)
    {
        if ((line.Take(DayAndMonthOnly()) ?? line.Take(MonthAndDayOnly())) is not { } date)
        {
            return null;
        }

        var year = line.Take(LoneYear()) is { } late ? Number(late, "year") : now.In(zone).Year;
        return ToDay(date, year, MonthOf(date), Number(date, "day"));
    }

    /// <param name="hasDay">Without a day or a T, digits such as 2026 aren't a time.</param>
    private static (TimeSpan Time, int Part)? ReadTime(Line line, bool hasDay)
    {
        var canBeCompact = hasDay || line.Rest.StartsWith('T');

        if ((line.Take(Clock()) ?? (canBeCompact ? line.Take(CompactClock()) : null) ?? line.Take(HourOnly())) is not { } time)
        {
            return null;
        }

        var hour = Number(time, "hour");
        var minute = time.Groups["minute"].Success ? Number(time, "minute") : 0;
        var second = time.Groups["second"].Success ? Number(time, "second") : 0;
        var half = time.Groups["half"].Value.ToUpperInvariant();

        // 24:00 is the end of the day, and second 60 a leap second, which Unix time doesn't have.
        var isRight = minute < 60
            && second <= 60
            && (half.Length > 0 ? hour is >= 1 and <= 12 : hour < 24 || (hour == 24 && minute == 0 && second == 0));

        if (!isRight)
        {
            throw new DateMistake("There is no such time.", time.Index);
        }

        if (half.Length > 0)
        {
            hour = (hour % 12) + (half == "P" ? 12 : 0);
        }

        var part = time.Groups["part"].Value;
        return (
            TimeSpan.FromSeconds((hour * 3600) + (minute * 60) + second),
            part.Length == 0 ? 0 : int.Parse(part.PadRight(9, '0')[..9], CultureInfo.InvariantCulture));
    }

    private static TimeZoneInfo? ReadZone(Line line)
    {
        var offset = line.Take(Offset());
        line.Take(In());
        var start = line.Start;
        var rest = line.Rest;

        if (offset is null && rest.Length == 0)
        {
            return null;
        }

        // Java writes the name of the zone behind the offset. The offset counts.
        var named = rest.Length == 0 ? null : Zone.Find(rest);

        if (rest.Length > 0 && named is null)
        {
            throw new DateMistake($"\"{rest}\" isn't part of a date, or a time zone that Kitbelt knows.", start);
        }

        return offset is null
            ? named!.Info
            : Zone.Find(offset.Value)?.Info
                ?? throw new DateMistake("There is no such time zone.", offset.Index);
    }

    private static (TimeSpan Offset, string? Note) OffsetOf(DateTime local, TimeZoneInfo zone)
    {
        // When the clocks go forward, an hour is missing. The time then counts as if they hadn't yet.
        if (zone.IsInvalidTime(local))
        {
            return (zone.GetUtcOffset(local.AddDays(-1)), "Skipped by summer time");
        }

        return zone.IsAmbiguousTime(local)
            ? (zone.GetAmbiguousTimeOffsets(local).Max(), "Happens twice, first one")
            : (zone.GetUtcOffset(local), null);
    }

    private static DateTime ToDay(Match match, int year, int month, int day) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified)
            : throw new DateMistake("There is no such day.", match.Index);

    private static int Number(Match match, string group) =>
        int.Parse(match.Groups[group].ValueSpan, CultureInfo.InvariantCulture);

    /// <summary>With two digits, it is a year from 1970 to 2069.</summary>
    private static int YearOf(Match match) =>
        Number(match, "year") + (match.Groups["year"].Length == 4 ? 0 : Number(match, "year") < 70 ? 2000 : 1900);

    private static int MonthOf(Match match) =>
        (("janfebmaraprmayjunjulaugsepoctnovdec".IndexOf(
            match.Groups["month"].Value[..3], StringComparison.OrdinalIgnoreCase)) / 3) + 1;

    /// <summary>A line of which one part after the other is taken away.</summary>
    private sealed class Line(string text)
    {
        private string _text = text;

        public string Rest => _text.Trim();

        public int Start => Rest.Length == 0 ? 0 : _text.Length - _text.TrimStart().Length;

        public Match? Take(Regex pattern)
        {
            if (pattern.Match(_text) is not { Success: true } match)
            {
                return null;
            }

            _text = _text[..match.Index] + new string(' ', match.Length) + _text[(match.Index + match.Length)..];
            return match;
        }
    }

    private const RegexOptions AnyCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // 8 or 14 digits that start like this century or the last one are a date, such as 20261220.
    [GeneratedRegex(@"^\s*(?!(19|20)[0-9]{2}(0[1-9]|1[0-2])([0-2][0-9]|3[01])([0-9]{6})?\s*\z)[-+]?(?<whole>[0-9]+)(\.[0-9]{1,9})?\s*\z")]
    private static partial Regex UnixTime();

    // 12 digits such as 202612201530.
    [GeneratedRegex(@"^\s*(19|20)[0-9]{2}(0[1-9]|1[0-2])(0[1-9]|[12][0-9]|3[01])([01][0-9]|2[0-3])[0-5][0-9]\s*\z")]
    private static partial Regex DateAndTime();

    [GeneratedRegex(@"([0-9]:[0-9]{2}:[0-9]{2}|T[0-9]{6})\z")]
    private static partial Regex BeforeDecimalComma();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex InBrackets();

    [GeneratedRegex(@"(?<![\p{L}/])(mon|tue(s)?|wed(nes)?|thu(rs?)?|fri|sat(ur)?|sun)(day)?(?![\p{L}/])\.?", AnyCase)]
    private static partial Regex Weekday();

    [GeneratedRegex(@"(?<![0-9])(?<year>[0-9]{4})(?<mark>[-/.])(?<month>[0-9]{1,2})\k<mark>(?<day>[0-9]{1,2})(?![0-9])([T:](?=[0-9]))?", AnyCase)]
    private static partial Regex YearFirst();

    [GeneratedRegex(@"(?<![0-9])(?<year>[0-9]{4})(?<month>[0-9]{2})(?<day>[0-9]{2})(?![0-9](?![0-9]{5}))")]
    private static partial Regex Compact();

    [GeneratedRegex(@"(?<![0-9])(?<first>[0-9]{1,2})(?<mark>[-/.])(?<second>[0-9]{1,2})\k<mark>(?<year>[0-9]{4}|[0-9]{2})(?![0-9])")]
    private static partial Regex YearLast();

    [GeneratedRegex(@"(?<![0-9])(?<day>[0-9]{1,2})(st|nd|rd|th)?[-/\s.]+(of\s+)?(?<month>" + Months + @")[-/\s.]+(?<year>[0-9]{4}|[0-9]{2}(?![:.]?[0-9]|\s?[ap]\.?m))(?![0-9])(:(?=[0-9]))?", AnyCase)]
    private static partial Regex DayAndMonthName();

    [GeneratedRegex(@"(?<!\p{L})(yesterday|today|tomorrow)(?!\p{L})", AnyCase)]
    private static partial Regex FromToday();

    [GeneratedRegex(@"(?<!\p{L})(?<month>" + Months + @")[-/\s.]+(?<day>[0-9]{1,2})(st|nd|rd|th)?[-/\s.]+(?<year>[0-9]{4})(?![0-9])", AnyCase)]
    private static partial Regex MonthNameAndDay();

    [GeneratedRegex(@"(?<![0-9])(?<day>[0-9]{1,2})(st|nd|rd|th)?[-\s.]+(of\s+)?(?<month>" + Months + @")(?!\p{L})\.?", AnyCase)]
    private static partial Regex DayAndMonthOnly();

    [GeneratedRegex(@"(?<!\p{L})(?<month>" + Months + @")[-\s.]+(?<day>[0-9]{1,2})(st|nd|rd|th)?(?![0-9])", AnyCase)]
    private static partial Regex MonthAndDayOnly();

    [GeneratedRegex(@"(?<![-+:0-9])(?<year>[0-9]{4})(?![:0-9])")]
    private static partial Regex LoneYear();

    [GeneratedRegex(@"(?<![-+0-9])(at\s+)?(?<hour>[0-9]{1,2}):(?<minute>[0-9]{2})(:(?<second>[0-9]{2})([.,](?<part>[0-9]+))?)?(?![0-9:])(\s?(?<half>[ap])\.?m(?!\p{L})\.?)?", AnyCase)]
    private static partial Regex Clock();

    [GeneratedRegex(@"^\s*T?(?<hour>[0-9]{2})(?<minute>[0-9]{2})(?<second>[0-9]{2})?([.,](?<part>[0-9]+))?(?![0-9])", AnyCase)]
    private static partial Regex CompactClock();

    [GeneratedRegex(@"(?<![-+:.0-9])(at\s+)?(?<hour>[0-9]{1,2})\s?(?<half>[ap])\.?m(?!\p{L})\.?", AnyCase)]
    private static partial Regex HourOnly();

    /// <summary>As in "9:00 in Tokyo".</summary>
    [GeneratedRegex(@"^\s*in\s+", AnyCase)]
    private static partial Regex In();

    [GeneratedRegex(@"(?<![\p{L}0-9/])((UTC|GMT)\s?)?[-+\u2212][0-9]{1,2}(:?[0-9]{2})?(?![0-9:])", AnyCase)]
    private static partial Regex Offset();
}
