namespace Kitbelt.Core.Tests;

public class BackgroundRunTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly BackgroundEnd Server = new("node")
    {
        While = new("While node in shop is running", "node in shop has ended.", () => true),
    };

    [Theory]
    [InlineData(0, "2 hours left")]
    [InlineData(1, "2 hours left")]
    [InlineData(60, "1 hour 59 minutes left")]
    [InlineData(3540, "1 hour 1 minute left")]
    [InlineData(3600, "1 hour left")]
    [InlineData(3660, "59 minutes left")]
    [InlineData(7080, "2 minutes left")]
    [InlineData(7140, "Less than a minute left")]
    public void Tells_how_much_time_is_left(int seconds, string expected) =>
        Assert.Equal(expected, For(hours: 2).Describe(Start.AddSeconds(seconds)));

    [Fact]
    public void Ends_when_the_time_is_up()
    {
        var run = For(hours: 2);

        Assert.False(run.IsOver(Start.AddHours(2).AddSeconds(-1), isThere: true));
        Assert.True(run.IsOver(Start.AddHours(2), isThere: true));
        // Such as after the lid was closed for a night.
        Assert.True(run.IsOver(Start.AddHours(20), isThere: true));
    }

    [Fact]
    public void Counts_long_times_in_days()
    {
        var run = new BackgroundRun(new("7 days") { After = TimeSpan.FromDays(7) }, Start);

        Assert.Equal("7 days left", run.Describe(Start));
        Assert.Equal("6 days 23 hours 59 minutes left", run.Describe(Start.AddMinutes(1)));
        Assert.Equal("1 day left", run.Describe(Start.AddDays(6)));
    }

    [Fact]
    public void Goes_on_until_the_user_stops_it()
    {
        var run = new BackgroundRun(new BackgroundEnd("Until I turn it off"), Start);

        Assert.False(run.IsOver(Start.AddDays(30), isThere: true));
        Assert.Equal("Until you turn it off", run.Describe(Start.AddDays(30)));
    }

    [Fact]
    public void Ends_when_the_program_is_gone()
    {
        var run = new BackgroundRun(Server, Start);

        Assert.Equal("While node in shop is running", run.Describe(Start));
        Assert.False(run.IsOver(Start.AddHours(9), isThere: true));
        Assert.False(run.IsOver(Start.AddHours(10), isThere: false));
        Assert.True(run.IsOver(Start.AddHours(10) + BackgroundRun.Patience, isThere: false));
        Assert.Equal("node in shop has ended.", run.DescribeEnd());
    }

    [Fact]
    public void Waits_for_a_program_that_restarts()
    {
        var run = new BackgroundRun(Server, Start);

        Assert.False(run.IsOver(Start.AddSeconds(5), isThere: false));
        Assert.False(run.IsOver(Start.AddSeconds(10), isThere: true));
        Assert.False(run.IsOver(Start.AddSeconds(16), isThere: false));
    }

    private static BackgroundRun For(int hours) =>
        new(new BackgroundEnd("A while") { After = TimeSpan.FromHours(hours) }, Start);
}
