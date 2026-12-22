namespace Kitbelt.Core.Tests;

public class LoupeLayoutTests
{
    private static readonly ScreenArea Main = new(0, 0, 1920, 1080);

    [Theory]
    [InlineData(1, 10)]
    [InlineData(1.25, 12)]
    [InlineData(1.5, 15)]
    [InlineData(2, 20)]
    [InlineData(3.5, 35)]
    public void Grows_with_the_display_scaling_in_whole_pixels(double scale, int cell)
    {
        var layout = new LoupeLayout(scale);

        Assert.Equal(cell, layout.Cell);
        Assert.Equal((LoupeLayout.Columns * cell) + (2 * layout.Border), layout.Width);
    }

    [Fact]
    public void Has_a_pixel_in_the_middle()
    {
        Assert.True(int.IsOddInteger(LoupeLayout.Columns));
        Assert.True(int.IsOddInteger(LoupeLayout.Rows));
    }

    [Fact]
    public void Is_below_and_right_of_the_pointer()
    {
        var layout = new LoupeLayout(1.5);

        Assert.Equal(new ScreenArea(130, 230, layout.Width, layout.Height), layout.Beside(100, 200, Main));
    }

    [Fact]
    public void Changes_sides_at_the_end_of_the_screen()
    {
        var layout = new LoupeLayout(1);
        var place = layout.Beside(1919, 1079, Main);

        Assert.Equal(1919 - 20, place.Right);
        Assert.Equal(1079 - 20, place.Bottom);
    }

    // Screens of different sizes and scaling, left of, above and right of the main one.
    public static TheoryData<int, int, int, int, double> Screens => new()
    {
        { 0, 0, 1366, 768, 1 },
        { -2560, -200, 2560, 1440, 1.25 },
        { 0, -2160, 3840, 2160, 2 },
        { 1920, 300, 1080, 1920, 1.5 },
    };

    [Theory, MemberData(nameof(Screens))]
    public void Stays_on_the_screen_of_the_pointer_and_never_covers_the_pixel(
        int left, int top, int width, int height, double scale)
    {
        var screen = new ScreenArea(left, top, width, height);
        var layout = new LoupeLayout(scale);

        for (var x = screen.Left; x < screen.Right; x += 7)
        {
            for (var y = screen.Top; y < screen.Bottom; y += 7)
            {
                var place = layout.Beside(x, y, screen);

                Assert.InRange(place.Left, screen.Left, screen.Right - place.Width);
                Assert.InRange(place.Top, screen.Top, screen.Bottom - place.Height);
                Assert.False(x >= place.Left && x < place.Right && y >= place.Top && y < place.Bottom);
            }
        }
    }
}

public class ScreenAreaTests
{
    [Theory]
    [InlineData(10, 20, 109, 51)]
    [InlineData(109, 51, 10, 20)]
    [InlineData(109, 20, 10, 51)]
    public void An_area_has_both_of_its_corners_in_any_direction(int x, int y, int otherX, int otherY) =>
        Assert.Equal(new ScreenArea(10, 20, 100, 32), ScreenArea.Between(x, y, otherX, otherY));

    [Fact]
    public void One_pixel_is_an_area_too() =>
        Assert.Equal(new ScreenArea(-5, 3, 1, 1), ScreenArea.Between(-5, 3, -5, 3));
}
