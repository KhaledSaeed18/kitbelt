using Kitbelt.Tools.Rulers;

namespace Kitbelt.Tools.Tests;

public class RulerLayoutTests
{
    [Fact]
    public void Numbers_stand_at_every_hundredth_pixel()
    {
        var ticks = new RulerLayout(1).Ticks(20, 301).ToArray();

        Assert.Equal([100, 200, 300], ticks.Where(tick => tick.HasNumber).Select(tick => tick.At));
        Assert.Equal((20, 300), (ticks[0].At, ticks[^1].At));
        Assert.Equal([200], new RulerLayout(2).Ticks(20, 301).Where(tick => tick.HasNumber).Select(tick => tick.At));
    }

    [Fact]
    public void A_number_never_leaves_the_ruler()
    {
        Assert.Equal(new Flag(100, 100, 125), RulerLayout.FlagFor(100, 25, 1366));
        Assert.Equal(new Flag(1365, 1341, 1366), RulerLayout.FlagFor(1365, 25, 1366));
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(97, 0)]
    [InlineData(96, -1)]
    [InlineData(106, 0)]
    [InlineData(109, 1)] // Close to the second one, though the number of the first is there too.
    [InlineData(115, 1)] // Two numbers are there, and the second is on top.
    [InlineData(135, -1)]
    public void A_click_takes_the_guide_that_is_meant(int at, int expected) =>
        Assert.Equal(expected, new RulerLayout(1).Find([RulerLayout.FlagFor(100, 24, 1366), RulerLayout.FlagFor(110, 24, 1366)], at));

    [Fact]
    public void A_click_that_shakes_is_no_drag()
    {
        Assert.False(new RulerLayout(1).IsDragged(100, 102));
        Assert.True(new RulerLayout(1).IsDragged(100, 97));
        Assert.False(new RulerLayout(2).IsDragged(100, 105));
    }
}
