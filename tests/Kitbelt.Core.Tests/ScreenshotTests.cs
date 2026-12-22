namespace Kitbelt.Core.Tests;

public class ScreenshotTests
{
    [Fact]
    public void Keeps_the_colors_and_can_be_seen_through_nowhere()
    {
        byte[] pixels = [1, 2, 3, 0, 4, 5, 6, 0];
        var screenshot = new Screenshot(pixels, 2, 1, 1);
        pixels[0] = 99;

        Assert.Equal([1, 2, 3, 255, 4, 5, 6, 255], screenshot.Draw());
    }

    [Fact]
    public void Needs_as_many_pixels_as_it_is_large() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Screenshot(new byte[8], 2, 2, 1));
}
