using Kitbelt.Tools.Breaks;

namespace Kitbelt.Tools.Tests;

public class BreakTimerTests
{
    private static readonly DateTime Start = new(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc);
    private readonly BreakTimer _timer = new(TimeSpan.FromMinutes(45), Start);

    [Fact]
    public void Reminds_after_the_chosen_time_and_again()
    {
        Assert.Null(Ask(44));
        Assert.Equal("Time for a break", Ask(45)?.Title);
        Assert.Null(Ask(46));
        Assert.Null(Ask(89));
        Assert.NotNull(Ask(90));
    }

    [Fact]
    public void Says_something_else_the_next_time() => Assert.NotEqual(Ask(45)!.Text, Ask(90)!.Text);

    [Fact]
    public void Time_away_is_a_break()
    {
        Assert.Null(Ask(40, idle: 5));
        Assert.Null(Ask(60));
        Assert.Null(Ask(84));
        Assert.NotNull(Ask(85));
    }

    [Fact]
    public void Waits_while_something_fills_the_screen()
    {
        Assert.Null(Ask(45, isBusy: true));
        Assert.Null(Ask(70, isBusy: true));
        Assert.NotNull(Ask(71));
    }

    [Fact]
    public void Tells_when_the_next_one_comes()
    {
        Assert.Equal("The next one comes in 45 minutes", _timer.Describe(Start));
        Assert.Equal("The next one comes in 5 minutes", _timer.Describe(Start.AddMinutes(40)));
        Assert.Equal("The next one comes soon", _timer.Describe(Start.AddMinutes(70)));
    }

    [Fact]
    public void Is_about_the_eyes_when_it_comes_often() =>
        Assert.Contains("20 seconds", new BreakTimer(TimeSpan.FromMinutes(20), Start).Ask(Start.AddMinutes(20), TimeSpan.Zero, false)?.Text);

    private Kitbelt.Core.Alert? Ask(int minute, int idle = 0, bool isBusy = false) =>
        _timer.Ask(Start.AddMinutes(minute), TimeSpan.FromMinutes(idle), isBusy);
}
