using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Dates;

/// <summary>Shows a date or a Unix time in every form, or turns a list of them into one form.</summary>
public static class DateTool
{
    private const string Form = "form";
    private const string NoZone = "no-zone";

    private const string AllForms = "All forms";
    private const string UnixTime = "Unix time";
    private const string Milliseconds = "Milliseconds";
    private const string Utc = "UTC";
    private const string YourTime = "Your time";
    private const string OtherZone = "Other time zone";

    public static TextTool Tool { get; } = new()
    {
        Id = "dates",
        Name = "Dates and Unix time",
        Description = "Convert dates, time zones and timestamps",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE787",
        OtherWords = ["timestamp", "epoch", "time zone", "iso 8601", "utc", "unix time"],
        InputHint = "Type now, a date or a Unix time, or several below each other",
        Field = new("zone", OtherZone, "Another time zone, such as Tokyo or America/New_York"),
        Options =
        [
            new(Form, "Show", AllForms, UnixTime, Milliseconds, Utc, YourTime, OtherZone),
            new(NoZone, "Dates without a time zone are in", YourTime, Utc),
        ],
        KeepLines = true,
        Fits = LooksLikeDate,
        Run = input =>
        {
            // Kitbelt runs for days, and a laptop travels.
            TimeZoneInfo.ClearCachedData();

            var now = DateTimeOffset.UtcNow;
            var moment = new Moment(now.ToUnixTimeSeconds(), now.Millisecond * 1_000_000);
            var pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;

            return Run(input, moment, TimeZoneInfo.Local, pattern.IndexOf('d') < pattern.IndexOf('M'));
        },
    };

    private static bool LooksLikeDate(string text)
    {
        const int longest = 60;
        var line = text.AsSpan().Trim();
        line = line[..(line.IndexOfAny('\r', '\n') is >= 0 and var end ? end : line.Length)].Trim();

        // A short number is more likely a port or an amount. These are the lengths of a Unix time today.
        if (line.Length is < 8 or > longest
            || !line.ContainsAnyInRange('0', '9')
            || (!line.ContainsAnyExceptInRange('0', '9') && line.Length is not (8 or 10 or 13 or 16 or 19)))
        {
            return false;
        }

        try
        {
            _ = new DateReader(new Moment(0, 0), TimeZoneInfo.Utc, isDayFirst: false).Read(line.ToString());
            return true;
        }
        catch (DateMistake)
        {
            return false;
        }
    }

    /// <param name="isDayFirst">Whether 3/4 is the third of April on this PC.</param>
    internal static TextResult Run(TextInput input, Moment now, TimeZoneInfo local, bool isDayFirst)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        var form = input.Options[Form];
        var other = Zone.Find(input.Field);

        if (other is null && (form == OtherZone || !string.IsNullOrWhiteSpace(input.Field)))
        {
            return new TextResult("")
            {
                Problem = new(
                    string.IsNullOrWhiteSpace(input.Field)
                        ? "Type the time zone here, such as Tokyo."
                        : "No time zone has this name. Try a big city nearby, or an offset such as +09:00.",
                    0,
                    InField: true),
            };
        }

        var reader = new DateReader(now, input.Options[NoZone] == Utc ? TimeZoneInfo.Utc : local, isDayFirst);
        var results = new List<string>();
        var notes = new List<string?>();
        var start = 0;

        foreach (var line in input.Text.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                try
                {
                    var read = reader.Read(line);
                    results.Add(Write(read.Moment, form, now, local, other));
                    notes.Add(read.Note);
                }
                catch (DateMistake mistake)
                {
                    return new TextResult("") { Problem = new(mistake.Message, start + mistake.Position) };
                }
            }

            start += line.Length + 1;
        }

        return new TextResult(string.Join(form == AllForms ? "\n\n" : "\n", results))
        {
            // With several dates, what was guessed only shows when it was the same for all of them.
            Note = notes.Distinct().Count() == 1 ? notes[0] : $"{results.Count} dates",
        };
    }

    private static string Write(Moment moment, string form, Moment now, TimeZoneInfo local, Zone? other) => form switch
    {
        UnixTime => moment.Seconds.ToString(CultureInfo.InvariantCulture),
        Milliseconds => moment.ToMilliseconds(),
        Utc => moment.ToIso(TimeZoneInfo.Utc),
        YourTime => moment.ToIso(local),
        OtherZone => moment.ToIso(other!.Info),
        _ => WriteAll(moment, now, local, other),
    };

    private static string WriteAll(Moment moment, Moment now, TimeZoneInfo local, Zone? other)
    {
        var lines = new List<(string Name, string Value)>
        {
            (UnixTime, moment.Seconds.ToString(CultureInfo.InvariantCulture)),
            (Milliseconds, moment.ToMilliseconds()),
            (Utc, moment.ToIso(TimeZoneInfo.Utc)),
            (YourTime, moment.ToIso(local)),
            ("Day", moment.In(local).ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture)),
            ("From now", moment.From(now)),
        };

        if (other is not null && other.Info != TimeZoneInfo.Utc)
        {
            lines.Insert(4, (other.Name, moment.ToIso(other.Info)));
        }

        var width = lines.Max(line => line.Name.Length) + 2;
        return string.Join('\n', lines.Select(line => line.Name.PadRight(width) + line.Value));
    }
}
