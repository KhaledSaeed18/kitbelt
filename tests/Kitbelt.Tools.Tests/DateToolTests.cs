using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;

namespace Kitbelt.Tools.Tests;

public class DateToolTests
{
    // Sunday, December 20, 2026, 12:00 in UTC.
    private static readonly Moment Now = new(1797768000, 0);
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Fact]
    public void Shows_a_unix_time_in_every_form() => Assert.Equal(
        """
        Unix time     1766188800
        Milliseconds  1766188800000
        UTC           2025-12-20T00:00:00Z
        Your time     2025-12-20T01:00:00+01:00
        Tokyo         2025-12-20T09:00:00+09:00
        Day           Saturday, December 20, 2025
        From now      12 months ago
        """.ReplaceLineEndings("\n"),
        Run("1766188800", field: "tokyo").Text);

    [Theory]
    [InlineData("1766188800", "2025-12-20T00:00:00Z", "Read as seconds")]
    [InlineData("1766188800123", "2025-12-20T00:00:00.123Z", "Read as milliseconds")]
    [InlineData("1766188800123456", "2025-12-20T00:00:00.123456Z", "Read as microseconds")]
    [InlineData("1766188800123456789", "2025-12-20T00:00:00.123456789Z", "Read as nanoseconds")]
    [InlineData("1766188800.25", "2025-12-20T00:00:00.25Z", "Read as seconds")]
    [InlineData("0", "1970-01-01T00:00:00Z", "Read as seconds")]
    [InlineData("-1", "1969-12-31T23:59:59Z", "Read as seconds")]
    [InlineData("-1.5", "1969-12-31T23:59:58.5Z", "Read as seconds")]
    public void Sees_the_unit_of_a_unix_time(string text, string date, string note)
    {
        var result = Run(text, "UTC");

        Assert.Equal(date, result.Text);
        Assert.Equal(note, result.Note);
    }

    [Theory]
    [InlineData("2026-12-20T09:30:00Z")]
    [InlineData("2026-12-20T09:30Z")]
    [InlineData("2026-12-20 10:30")]
    [InlineData("2026/12/20 10:30:00")]
    [InlineData("2026-12-20T10:30:00+01:00")]
    [InlineData("2026-12-20T10:30:00+01:00[Europe/Berlin]")]
    [InlineData("\"2026-12-20T04:30:00.000-05:00\",")]
    [InlineData("20261220T093000Z")]
    [InlineData("20261220103000")]
    [InlineData("Sun, 20 Dec 2026 09:30:00 GMT")]
    [InlineData("Sun, 20 Dec 2026 04:30:00 EST")]
    [InlineData("Sun Dec 20 10:30:00 2026 +0100")]
    [InlineData("Sun Dec 20 10:30:00 CET 2026")]
    [InlineData("Sun Dec 20 2026 10:30:00 GMT+0100 (Central European Standard Time)")]
    [InlineData("[20/Dec/2026:10:30:00 +0100]")]
    [InlineData("December 20, 2026 at 10:30 AM")]
    [InlineData("20th of December 2026, 10:30")]
    [InlineData("20.12.2026 10:30")]
    [InlineData("12/20/2026, 10:30:00 AM")]
    [InlineData("20/12/26 10:30")]
    [InlineData("Dec 20,2026 10:30")]
    [InlineData("1797759000, ")]
    [InlineData("Dec 20 10:30")]
    [InlineData("10:30")]
    [InlineData("6:30 pm Tokyo")]
    [InlineData("18:30 in Asia/Tokyo")]
    [InlineData("2026-12-20 18:30 UTC+9")]
    [InlineData("2026-12-20 4:30 new york")]
    [InlineData("2026-12-20 15:00 Mumbai")]
    public void Reads_a_date_in_many_forms(string text) => Assert.Equal("2026-12-20T09:30:00Z", Run(text, "UTC").Text);

    [Theory]
    [InlineData("now", "2026-12-20T12:00:00Z")]
    [InlineData("2026-12-20", "2026-12-19T23:00:00Z")]
    [InlineData("9am", "2026-12-20T08:00:00Z")]
    [InlineData("12:00 am", "2026-12-19T23:00:00Z")]
    [InlineData("2026-07-01 12:00", "2026-07-01T10:00:00Z")]
    [InlineData("2026-12-20T24:00Z", "2026-12-21T00:00:00Z")]
    [InlineData("2016-12-31T23:59:60Z", "2017-01-01T00:00:00Z")]
    [InlineData("2026-12-20T09:30:00.123456789Z", "2026-12-20T09:30:00.123456789Z")]
    [InlineData("2026-12-20T09:30:00,5Z", "2026-12-20T09:30:00.5Z")]
    [InlineData("0001-01-01T00:00:00Z", "0001-01-01T00:00:00Z")]
    [InlineData("9999-12-31T23:59:59.999Z", "9999-12-31T23:59:59.999Z")]
    [InlineData("May 1 2026 UTC", "2026-05-01T00:00:00Z")]
    public void Knows_what_is_meant(string text, string date) => Assert.Equal(date, Run(text, "UTC").Text);

    [Theory]
    [InlineData("202612201530", "Read as milliseconds, not as a date")]
    [InlineData("202612201530\n202612211530", "Read as milliseconds, not as a date")]
    [InlineData("202613201530", "Read as milliseconds")]
    [InlineData("202612202530", "Read as milliseconds")]
    [InlineData("-202612201530", "Read as milliseconds")]
    [InlineData("176618880000", "Read as milliseconds")]
    [InlineData("20261220T1530", null)]
    public void Says_when_milliseconds_look_like_a_date(string text, string? note) =>
        Assert.Equal(note, Run(text, "UTC").Note);

    [Theory]
    [InlineData(true, "2026-04-03T00:00:00Z", "Read as day, month")]
    [InlineData(false, "2026-03-04T00:00:00Z", "Read as month, day")]
    public void Reads_an_unclear_date_as_this_pc_writes_it(bool isDayFirst, string date, string note)
    {
        var result = Run("3/4/2026 UTC", "UTC", isDayFirst: isDayFirst);

        Assert.Equal(date, result.Text);
        Assert.Equal(note, result.Note);
    }

    [Theory]
    [InlineData("2026-03-29 02:30", "2026-03-29T03:30:00+02:00", "Skipped by summer time")]
    [InlineData("2026-10-25 02:30", "2026-10-25T02:30:00+02:00", "Happens twice, first one")]
    [InlineData("2026-10-25 12:00", "2026-10-25T12:00:00+01:00", null)]
    public void Knows_summer_time(string text, string date, string? note)
    {
        var result = Run(text, "Your time");

        Assert.Equal(date, result.Text);
        Assert.Equal(note, result.Note);
    }

    [Fact]
    public void Turns_a_list_into_one_form()
    {
        var result = Run("2026-12-20T00:00:00Z\n\n2026-12-21 UTC\n", "Unix time");

        Assert.Equal("1797724800\n1797811200", result.Text);
        Assert.Equal("1797724800000", Run("2026-12-20T00:00:00Z", "Milliseconds").Text);
    }

    [Fact]
    public void Reads_dates_without_a_zone_as_utc_when_chosen() =>
        Assert.Equal("2026-12-20T10:30:00Z", Run("2026-12-20 10:30", "UTC", noZone: "UTC").Text);

    [Theory]
    [InlineData("tokyo", "2026-12-20T21:00:00+09:00")]
    [InlineData("America/New_York", "2026-12-20T07:00:00-05:00")]
    [InlineData("New york", "2026-12-20T07:00:00-05:00")]
    [InlineData("port au prince", "2026-12-20T07:00:00-05:00")]
    [InlineData("buenos aires", "2026-12-20T09:00:00-03:00")]
    [InlineData("port of spain", "2026-12-20T08:00:00-04:00")]
    [InlineData("us/eastern", "2026-12-20T07:00:00-05:00")]
    [InlineData("pacific time", "2026-12-20T04:00:00-08:00")]
    [InlineData("new delhi", "2026-12-20T17:30:00+05:30")]
    [InlineData("+5", "2026-12-20T17:00:00+05:00")]
    [InlineData("utc-03:30", "2026-12-20T08:30:00-03:30")]
    [InlineData("pst", "2026-12-20T04:00:00-08:00")]
    [InlineData("gmt", "2026-12-20T12:00:00Z")]
    [InlineData("jst", "2026-12-20T21:00:00+09:00")]
    [InlineData("hst", "2026-12-20T02:00:00-10:00")]
    [InlineData("fiji", "2026-12-21T00:00:00+12:00")]
    [InlineData("São Paulo", "2026-12-20T09:00:00-03:00")]
    [InlineData("zürich", "2026-12-20T13:00:00+01:00")]
    [InlineData("India", "2026-12-20T17:30:00+05:30")]
    [InlineData("germany", "2026-12-20T13:00:00+01:00")]
    [InlineData("UK", "2026-12-20T12:00:00+00:00")]
    public void Finds_the_other_time_zone(string field, string date) =>
        Assert.Equal(date, Run("now", "Other time zone", field).Text);

    [Theory]
    [InlineData("", "Other time zone")]
    [InlineData("nowhere", "All forms")]
    [InlineData("Brazil", "All forms")]
    [InlineData("am", "All forms")]
    [InlineData("+25", "All forms")]
    [InlineData("BST", "All forms")]
    [InlineData("IST", "All forms")]
    [InlineData("ast", "All forms")]
    [InlineData("SST", "All forms")]
    [InlineData("..\\x", "All forms")]
    public void Explains_a_missing_or_unknown_zone(string field, string form) =>
        Assert.True(Run("now", form, field).Problem?.InField);

    [Theory]
    [InlineData("hello", 0)]
    [InlineData("now\n  hello", 6)]
    [InlineData("2026-02-30", 0)]
    [InlineData("2026-13-01", 0)]
    [InlineData("2026-12-20 25:00", 11)]
    [InlineData("2026-12-20 13:00 pm", 11)]
    [InlineData("2026-12-20 10:00 Nowhere", 17)]
    [InlineData("2026-12-20 10:00 +99:00", 17)]
    [InlineData("123456789012345678901234567890", 0)]
    [InlineData("9999999999999999999999", 0)]
    [InlineData("9999-12-31T23:59:59-05:00", 0)]
    [InlineData("9999-12-31T24:00", 0)]
    [InlineData("\"", 0)]
    public void Explains_a_mistake(string text, int position)
    {
        var problem = Run(text).Problem;

        Assert.NotNull(problem);
        Assert.Equal(position, problem.Position);
    }

    [Fact]
    public void Survives_any_input()
    {
        var random = new Random(5);
        string[] parts =
        [
            "20", "12", "2026", "1", "99", "0", "-", "/", ".", ":", " ", "T", "Z", "+", "Dec", "May", "Mon", "am", "pm", "UTC",
            "Tokyo", "0000", "9999", "31", "(", ")", "[", "\"", ",", "EST", "in", "at", "é", "\u2212", "1766188800",
        ];

        for (var round = 0; round < 50_000; round++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 12)).Select(_ => parts[random.Next(parts.Length)]));
            var result = Run(text, field: round % 2 == 0 ? "Tokyo" : "");

            Assert.True(result.Problem is null || result.Problem.Position <= text.Length, text);
        }
    }

    /// <summary>What it writes has to mean the same moment when it is read again.</summary>
    [Fact]
    public void Reads_what_it_writes()
    {
        var random = new Random(6);

        for (var round = 0; round < 5000; round++)
        {
            var seconds = random.NextInt64(-30_000_000_000, 200_000_000_000).ToString(CultureInfo.InvariantCulture);
            var date = DateTimeOffset.FromUnixTimeSeconds(long.Parse(seconds, CultureInfo.InvariantCulture));

            Assert.Equal(seconds, Run(date.ToString("O", CultureInfo.InvariantCulture), "Unix time").Text);
            Assert.Equal(seconds, Run(date.ToString("R", CultureInfo.InvariantCulture), "Unix time").Text);
            Assert.Equal(seconds, Run(Run(date.ToString("O", CultureInfo.InvariantCulture), "Your time").Text, "Unix time").Text);
        }
    }

    [Theory]
    [InlineData("tomorrow", "2026-12-21T00:00:00Z")]
    [InlineData("Yesterday 15:00", "2026-12-19T15:00:00Z")]
    [InlineData("today at 9:30 PM", "2026-12-20T21:30:00Z")]
    [InlineData("12-Dec-10", "2010-12-12T00:00:00Z")]
    [InlineData("20 Dec 26", "2026-12-20T00:00:00Z")]
    [InlineData("20-Dec-99 09:30", "1999-12-20T09:30:00Z")]
    [InlineData("20 Dec 09:30", "2026-12-20T09:30:00Z")]
    public void Reads_near_days_and_short_years(string text, string date) =>
        Assert.Equal(date, Run(text, "UTC", noZone: "UTC").Text);

    [Theory]
    [InlineData("2026-12")]
    [InlineData("2026-355")]
    public void Does_not_take_a_year_for_a_time(string text) => Assert.NotNull(Run(text, "UTC").Problem);

    [Fact]
    public void Is_quick_with_a_huge_line() => Assert.NotNull(Run(new string('(', 200_000)).Problem);

    // Each date is a round time away from now, except where one day is missing.
    [Theory]
    [InlineData("2024-12-20 12:00", "2 years ago")]
    [InlineData("2024-12-21 12:00", "23 months ago")]
    [InlineData("2022-12-20 12:00", "4 years ago")]
    [InlineData("2022-12-21 12:00", "3 years ago")]
    [InlineData("2026-02-20 12:00", "10 months ago")]
    [InlineData("2026-02-21 12:00", "9 months ago")]
    [InlineData("2026-10-20 12:00", "2 months ago")]
    [InlineData("2026-10-21 12:00", "60 days ago")]
    [InlineData("2027-02-20 12:00", "in 2 months")]
    [InlineData("2028-12-20 12:00", "in 2 years")]
    [InlineData("0001-01-01 00:00", "2025 years ago")]
    [InlineData("9999-12-31 23:59", "in 7973 years")]
    public void Counts_months_and_years_on_the_calendar(string text, string expected) =>
        Assert.EndsWith($"From now      {expected}", Run(text, noZone: "UTC").Text);

    private static TextResult Run(
        string text, string form = "All forms", string field = "", string noZone = "Your time", bool isDayFirst = false) =>
        DateTool.Run(
            new TextInput(text, field, new Dictionary<string, string> { ["form"] = form, ["no-zone"] = noZone }),
            Now,
            Berlin,
            isDayFirst);
}
