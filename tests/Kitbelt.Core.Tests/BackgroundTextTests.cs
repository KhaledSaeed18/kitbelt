using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class BackgroundTextTests
{
    private static BackgroundText Numbers() => new("Numbers", "1", text => $"{int.Parse(text)}");

    [Fact]
    public void Keeps_it_written_the_usual_way_and_tells_only_changes()
    {
        var text = Numbers();
        var changes = 0;
        text.Changed += () => changes++;

        Assert.Null(text.Use(" 07 "));
        Assert.Null(text.Use("7"));
        Assert.Equal(("7", 1), (text.Value, changes));
    }

    [Fact]
    public void Keeps_the_old_one_after_a_mistake()
    {
        var text = Numbers();
        text.Use("7");

        Assert.NotNull(text.Use("seven"));
        Assert.Equal("7", text.Value);
    }
}
