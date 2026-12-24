using Kitbelt.Core;
using Kitbelt.Tools.Design;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Tests;

public class DesignPlaceTests
{
    [Theory]
    [InlineData("x 100, y 80", "x 100, y 80")]
    [InlineData(" X:100 Y=-80 ", "x 100, y -80")]
    [InlineData("100, 80", "x 100, y 80")]
    [InlineData("100 80", "x 100, y 80")]
    [InlineData("  ", "x 0, y 0")]
    public void Reads_a_place(string typed, string written) =>
        Assert.Equal(written, DesignPlace.Read(typed).ToString());

    [Theory]
    [InlineData("100")]
    [InlineData("x 1.5, y 2")]
    [InlineData("y 5, x 6")]
    [InlineData("x 123456, y 1")]
    public void Says_what_is_wrong(string typed) =>
        Assert.Contains($"“{typed}”", Assert.Throws<FormatException>(() => DesignPlace.Read(typed)).Message);

    [Theory]
    [InlineData(100, 80, 100, 60)]
    [InlineData(0, 0, 0, 0)] // No room above, so it lies on the design.
    [InlineData(-500, -3000, 0, 0)]
    [InlineData(5000, 5000, 1266, 700)]
    public void The_handle_can_always_be_reached(int x, int y, int left, int top) =>
        Assert.Equal(new ScreenArea(left, top, 100, 20), new DesignPlace(x, y).HandleFor(100, 20, new(0, 0, 1366, 720)));

    [Theory]
    [InlineData(10, 10, 1)]
    [InlineData(1366, 10, 2)]
    [InlineData(-50, 900, 1)]
    [InlineData(9000, 0, 2)]
    public void Belongs_to_the_closest_screen(int x, int y, double scale)
    {
        DesktopScreen[] screens = [new(new(0, 0, 1366, 768), new(0, 0, 1366, 720), 1), new(new(1366, 0, 3840, 2160), new(1366, 0, 3840, 2100), 2)];
        Assert.Equal(scale, new DesignPlace(x, y).ScreenOf(screens).Scale);
    }
}
