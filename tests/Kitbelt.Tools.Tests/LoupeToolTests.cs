using Kitbelt.Core;
using Kitbelt.Tools.Loupe;

namespace Kitbelt.Tools.Tests;

public class LoupeToolTests
{
    [Theory]
    [InlineData(2, 1, 161, 101)]
    [InlineData(4, 1, 81, 51)]
    [InlineData(16, 1, 21, 13)]
    [InlineData(4, 1.5, 121, 75)]
    public void Shows_less_of_the_screen_the_larger_it_makes_it(int zoom, double scale, int columns, int rows)
    {
        var size = LoupeSize.For(zoom, scale);

        Assert.Equal((columns, rows), (size.Columns, size.Rows));
        Assert.Equal(columns * zoom, size.Width);
    }

    [Fact]
    public void One_pixel_is_always_in_the_middle()
    {
        foreach (var zoom in (int[])[2, 4, 8, 16])
        {
            for (var scale = 1.0; scale <= 5; scale += 0.25)
            {
                var size = LoupeSize.For(zoom, scale);
                Assert.True(size.Columns % 2 == 1 && size.Rows % 2 == 1);
            }
        }
    }

    [Fact]
    public void Lies_next_to_the_pointer_and_never_under_it()
    {
        var screen = new ScreenArea(0, 0, 1366, 768);

        for (var x = 0; x < 1366; x += 5)
        {
            for (var y = 0; y < 768; y += 5)
            {
                var place = LoupeLayout.Beside(x, y, 326, 206, 24, screen);

                Assert.False(place.Contains(x, y));
                Assert.True(screen.Contains(place));
            }
        }
    }

    [Fact]
    public void Every_choice_for_the_size_is_a_number_first() =>
        Assert.All(LoupeTool.Tool.Options.Single().Choices, choice => Assert.True(int.Parse(choice.Split(' ')[0]) > 1));
}
