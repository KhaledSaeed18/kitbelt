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
    [InlineData("168 hours", 10080, "168 hours")]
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
    [InlineData("h")]
    public void Leaves_everything_else_to_the_search(string typed) => Assert.Null(TypedTime.Read(typed));
}
