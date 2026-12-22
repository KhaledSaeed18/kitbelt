namespace Kitbelt.Core.Tests;

public class ScreenshotTests
{
    [Fact]
    public void Keeps_the_colors_and_can_be_seen_through_nowhere()
    {
        byte[] pixels = [1, 2, 3, 0, 4, 5, 6, 0];
        var screenshot = new Screenshot(pixels, 2, 1, 1);
        pixels[0] = 99;

        Assert.Equal([1, 2, 3, 255, 4, 5, 6, 255], screenshot.Draw(NoDigits));
    }

    [Fact]
    public void Needs_as_many_pixels_as_it_is_large() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Screenshot(new byte[8], 2, 2, 1));

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void An_arrow_is_red_from_start_to_tip_and_has_a_white_edge(double scale)
    {
        var screenshot = Gray(200, 100, scale);
        screenshot.Add(new ArrowMark(20, 50, 180, 50));
        var drawn = screenshot.Draw(NoDigits);

        Assert.All(Enumerable.Range(20, 155), x => Assert.Equal(MarkPainter.Color, At(drawn, 200, x, 50)));
        Assert.Contains(Enumerable.Range(0, 100), y => At(drawn, 200, 60, y) == new Rgb(255, 255, 255));
        Assert.Equal(new Rgb(128, 128, 128), At(drawn, 200, 60, 20));
        Assert.Equal(new Rgb(128, 128, 128), At(drawn, 200, 195, 50));
    }

    [Theory]
    [InlineData(10, 10, 190, 90)]
    [InlineData(190, 90, 10, 10)]
    [InlineData(20, 90, 26, 10)]
    [InlineData(100, 10, 100, 90)]
    [InlineData(10, 88, 190, 90)]
    public void An_arrow_has_no_gap_in_any_direction(int fromX, int fromY, int toX, int toY)
    {
        var screenshot = Gray(200, 100, 1);
        screenshot.Add(new ArrowMark(fromX, fromY, toX, toY));
        var drawn = screenshot.Draw(NoDigits);

        Assert.All(Enumerable.Range(0, 95), percent => Assert.Equal(
            MarkPainter.Color,
            At(drawn, 200, fromX + ((toX - fromX) * percent / 100), fromY + ((toY - fromY) * percent / 100))));
    }

    [Fact]
    public void Numbers_count_up_and_start_again_after_undo()
    {
        var screenshot = Gray(100, 100, 1);
        var asked = new List<int>();
        screenshot.Add(new NumberMark(20, 20));
        screenshot.Add(new ArrowMark(0, 0, 50, 50));
        screenshot.Add(new NumberMark(60, 60));
        screenshot.Draw(Remember);
        screenshot.Undo();
        screenshot.Draw(Remember, new NumberMark(70, 70));

        Assert.Equal([1, 2, 1, 2], asked);

        byte[] Remember(int number, int size)
        {
            asked.Add(number);
            return new byte[size * size];
        }
    }

    [Fact]
    public void Hidden_pixels_leave_nothing_but_their_average()
    {
        // The same pixels in another order have to look the same, or else something could be worked out.
        var pixels = new byte[60 * 40 * 4];
        new Random(1).NextBytes(pixels);
        var other = pixels.Chunk(4).Reverse().SelectMany(pixel => pixel).ToArray();

        Assert.Equal(Hidden(pixels), Hidden(other));

        static byte[] Hidden(byte[] pixels)
        {
            var screenshot = new Screenshot(pixels, 60, 40, 1);
            screenshot.Add(new HideMark(new(0, 0, 60, 40)));
            return screenshot.Draw(NoDigits);
        }
    }

    [Fact]
    public void Hiding_changes_nothing_outside_of_the_area()
    {
        var pixels = new byte[60 * 40 * 4];
        new Random(1).NextBytes(pixels);
        var screenshot = new Screenshot(pixels, 60, 40, 1);
        var before = screenshot.Draw(NoDigits);
        screenshot.Add(new HideMark(new(10, 10, 20, 15)));
        var after = screenshot.Draw(NoDigits);

        for (var y = 0; y < 40; y++)
        {
            for (var x = 0; x < 60; x++)
            {
                if (x is < 10 or >= 30 || y is < 10 or >= 25)
                {
                    Assert.Equal(At(before, 60, x, y), At(after, 60, x, y));
                }
            }
        }
    }

    [Fact]
    public void An_arrow_stays_on_top_of_what_is_hidden_later()
    {
        var screenshot = Gray(100, 100, 1);
        screenshot.Add(new ArrowMark(10, 50, 90, 50));
        screenshot.Add(new HideMark(new(0, 0, 100, 100)));

        Assert.Equal(MarkPainter.Color, At(screenshot.Draw(NoDigits), 100, 40, 50));
    }

    [Fact]
    public void Marks_over_the_edge_and_without_a_size_are_no_problem()
    {
        var screenshot = Gray(10, 10, 2);
        screenshot.Add(new ArrowMark(5, 5, 5, 5));
        screenshot.Add(new ArrowMark(-50, -50, 60, 70));
        screenshot.Add(new NumberMark(0, 9));
        screenshot.Add(new HideMark(new(-5, -5, 100, 100)));
        screenshot.Add(new HideMark(new(50, 50, 5, 5)));

        Assert.Equal(400, screenshot.Draw((_, size) => new byte[size * size]).Length);
    }

    [Fact]
    public void Undo_brings_the_picture_back_as_it_was()
    {
        var screenshot = Gray(30, 30, 1);
        var before = screenshot.Draw(NoDigits);
        screenshot.Add(new HideMark(new(0, 0, 9, 9)));
        screenshot.Undo();
        screenshot.Undo();

        Assert.Equal(before, screenshot.Draw(NoDigits));
    }

    [Fact]
    public void White_digits_can_be_read_on_the_color() =>
        Assert.True(Rgb.Contrast(MarkPainter.Color, new(255, 255, 255)) >= 4.5);

    private static byte[] NoDigits(int number, int size) => new byte[size * size];

    private static Screenshot Gray(int width, int height, double scale) =>
        new([.. Enumerable.Repeat((byte)128, width * height * 4)], width, height, scale);

    private static Rgb At(byte[] pixels, int width, int x, int y)
    {
        var at = ((y * width) + x) * 4;
        return new(pixels[at + 2], pixels[at + 1], pixels[at]);
    }
}
