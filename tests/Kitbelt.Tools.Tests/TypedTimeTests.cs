using Kitbelt.Tools.KeepAwake;

namespace Kitbelt.Tools.Tests;

public class TypedTimeTests
{
    [Theory]
    [InlineData("45 min", 45, "45 minutes")]
    [InlineData("45m", 45, "45 minutes")]
    [InlineData("1 minute", 1, "1 minute")]
    [InlineData(" 1h30m ", 90, "1 hour 30 minutes")]
    [InlineData("1.5 hours", 90, "1 hour 30 minutes")]
    [InlineData("1,5 h", 90, "1 hour 30 minutes")]
    [InlineData("8 H", 480, "8 hours")]
    [InlineData("1h30", 90, "1 hour 30 minutes")]
    [InlineData("2 h 5", 125, "2 hours 5 minutes")]
    [InlineData("1:30", 90, "1 hour 30 minutes")]
    [InlineData("0:45", 45, "45 minutes")]
    [InlineData("36:00", 2160, "1 day 12 hours")]
    [InlineData("1 day", 1440, "1 day")]
    [InlineData("1.5 days", 2160, "1 day 12 hours")]
    [InlineData("1d 2h 30m", 1590, "1 day 2 hours 30 minutes")]
    [InlineData("7 days", 10080, "7 days")]
    [InlineData("168 hours", 10080, "7 days")]
    public void Reads_a_time(string typed, int minutes, string name)
    {
        var end = TypedTime.Read(typed);

        Assert.Equal(name, end?.Name);
        Assert.Equal(TimeSpan.FromMinutes(minutes), end?.After);
    }

    [Theory]
    [InlineData("")]
    [InlineData("3000")]
    [InlineData("node")]
    [InlineData("0 min")]
    [InlineData("169 hours")]
    [InlineData("8 days")]
    [InlineData("0:00")]
    [InlineData("1:5")]
    [InlineData("1:75")]
    [InlineData("1h75")]
    [InlineData(":3000")]
    [InlineData("h")]
    [InlineData("d")]
    public void Leaves_everything_else_to_the_search(string typed) => Assert.Null(TypedTime.Read(typed));
}
