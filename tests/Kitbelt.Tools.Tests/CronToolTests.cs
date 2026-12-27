using Kitbelt.Core;
using Kitbelt.Tools.Cron;

namespace Kitbelt.Tools.Tests;

public class CronToolTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 11, 30, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Theory]
    [InlineData("* * * * *", "Every minute")]
    [InlineData("*/5 * * * *", "Every 5 minutes")]
    [InlineData("*/7 * * * *", "Every 7 minutes, starting over each hour")]
    [InlineData("0 * * * *", "At minute 0 of every hour")]
    [InlineData("15,45 * * * *", "At minutes 15 and 45 of every hour")]
    [InlineData("0 9 * * *", "At 09:00 every day")]
    [InlineData("0 9 * * 1-5", "At 09:00 on Monday to Friday")]
    [InlineData("30 8,17 * * MON,thu", "At 08:30 and 17:30 on Monday and Thursday")]
    [InlineData("0 0 * * 0,6", "At 00:00 on Saturday and Sunday")]
    [InlineData("0 0 * * sat-sun", "At 00:00 on Saturday and Sunday")]
    [InlineData("0 0 * * 5-7", "At 00:00 on Friday to Sunday")]
    [InlineData("0 0 1 * *", "At 00:00 on day 1 of the month")]
    [InlineData("0 0 1,15 * *", "At 00:00 on days 1 and 15 of the month")]
    [InlineData("0 0 1 1 *", "At 00:00 on day 1 of the month in January")]
    [InlineData("0 6 * jun-aug *", "At 06:00 every day in June to August")]
    [InlineData("0 0 13 * 5", "At 00:00 on day 13 of the month, and also on Friday")]
    [InlineData("0 0 */2 * *", "At 00:00 on every 2nd day of the month, starting with the 1st")]
    [InlineData("0 */2 * * *", "Every 2 hours")]
    [InlineData("10 */6 * * *", "At minute 10, every 6 hours")]
    [InlineData("*/15 9-17 * * 1-5", "Every 15 minutes from 09:00 to 17:59 on Monday to Friday")]
    [InlineData("* 3,5 * * *", "Every minute in the hours 03:00 and 05:00")]
    [InlineData("*/10 * * * * *", "Every 10 seconds")]
    [InlineData("0 */5 * * * *", "Every 5 minutes")]
    [InlineData("30 0 9 * * *", "At 09:00:30 every day")]
    [InlineData("0 0 12 ? * 2-6", "At 12:00 on Monday to Friday")]
    [InlineData("0 0 12 ? * MON-FRI", "At 12:00 on Monday to Friday")]
    [InlineData("@daily", "At 00:00 every day")]
    [InlineData("@weekly", "At 00:00 on Sunday")]
    [InlineData("0 5 * * * /usr/bin/backup --all", "At 05:00 every day")]
    public void Says_it_in_words(string cron, string words) => Assert.Equal(words, CronWords.Of(CronPlan.Read(cron)));

    [Fact]
    public void Shows_the_next_times()
    {
        var ran = Run("0 9 * * 1-5");

        Assert.StartsWith("At 09:00 on Monday to Friday\n\nMon 2026-12-28 09:00\nTue 2026-12-29 09:00\n", ran.Text);
        Assert.Equal(12, ran.Text.Split('\n').Length);
        Assert.Equal("In your time", ran.Note);
    }

    [Fact]
    public void Shows_both_clocks_for_another_time_zone()
    {
        var ran = Run("0 0 * * *", "UTC");

        Assert.Contains("\n\nThere                  Your time\nMon 2026-12-28 00:00   Mon 2026-12-28 01:00\n", ran.Text);
        Assert.Equal("In UTC", ran.Note);
        Assert.True(Run("0 0 * * *", "Nowhere").Problem?.InField);
    }

    [Theory]
    [InlineData("0 0 29 2 *", "2028-02-29")]
    [InlineData("0 0 29 2 */7", "2032-02-29")]
    [InlineData("0 0 13 * 5", "2027-01-01")]
    [InlineData("0 0 */30 * 5", "2027-01-01")]
    public void Finds_rare_days(string cron, string day) => Assert.Contains(day, Run(cron).Text.Split('\n')[2]);

    [Fact]
    public void Leaves_out_times_that_a_clock_skips()
    {
        var times = Run("30 2 * 3 *").Text;

        Assert.DoesNotContain("2027-03-28", times);

        // On the last Sunday of October, 02:30 comes twice, and counts once.
        Assert.Single(Run("30 2 31 10 *").Text.Split('\n'), line => line.Contains("2027-10-31"));
    }

    [Fact]
    public void Says_when_it_never_runs()
    {
        var ran = Run("0 0 30 2 *");

        Assert.Equal(("Never runs", true), (ran.Note, ran.IsNo));
    }

    [Fact]
    public void Reads_a_crontab()
    {
        var ran = Run("# backups\nMAILTO=me\n0 5 * * * /usr/bin/backup\n\n@hourly clean\n");

        Assert.Equal("2 lines", ran.Note);
        Assert.Equal("0 5 * * * /usr/bin/backup\n  At 05:00 every day\n  Next: Mon 2026-12-28 05:00", ran.Text.Split("\n\n")[0]);
    }

    [Theory]
    [InlineData("0 9 * *", 7, "five parts")]
    [InlineData("60 9 * * *", 0, "There is no minute 60. Minutes go from 0 to 59.")]
    [InlineData("0 9 * * 1,8", 10, "There is no weekday 8.")]
    [InlineData("0 9 * foo *", 6, "foo isn't a month.")]
    [InlineData("*/0 * * * *", 0, "After a /")]
    [InlineData("0 17-9 * * *", 2, "17-9 goes backwards.")]
    [InlineData("0 0 L * *", 4, "L, W and #")]
    [InlineData("0 0 1,, * *", 6, "Something is missing here.")]
    [InlineData("@reboot run", 0, "@reboot has no times.")]
    [InlineData("0 0 0 ? * 0", 10, "from 1 for Sunday")]
    [InlineData("0 0 0 1 1 ? 2027", 12, "year")]
    public void Says_what_is_wrong(string cron, int position, string message)
    {
        var problem = Run(cron).Problem!;

        Assert.Equal(position, problem.Position);
        Assert.Contains(message, problem.Message);
    }

    [Fact]
    public void Says_when_quartz_counts_other_weekdays() => Assert.Equal("Sunday is 1, as in Quartz", Run("0 0 12 ? * 2").Note);

    private static TextResult Run(string text, string zone = "") => CronTool.Run(new(text, zone, new Dictionary<string, string>()), Now, Berlin);
}
