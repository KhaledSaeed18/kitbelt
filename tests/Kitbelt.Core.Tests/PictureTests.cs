using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class PictureTests
{
    /// <summary>All four parts of a pixel are the same number, which is enough to see where it goes.</summary>
    private static Picture Of(int width, params byte[] values) =>
        new("test", [.. values.SelectMany(value => Enumerable.Repeat(value, 4))], width, values.Length / width);

    private static byte[] Values(Picture picture) => [.. picture.Pixels.Where((_, at) => at % 4 == 0)];

    [Fact]
    public void Half_the_size_mixes_four_pixels()
    {
        var half = Of(4, 0, 100, 200, 200, 100, 200, 200, 200).Resize(0.5);

        Assert.Equal((2, 1), (half.Width, half.Height));
        Assert.Equal([100, 200], Values(half));
    }

    [Fact]
    public void A_pixel_that_is_covered_in_part_counts_in_part() =>
        Assert.Equal([60, 180], Values(Of(3, 0, 180, 180).Resize(2 / 3.0)));

    [Fact]
    public void Larger_keeps_the_colors_and_the_edges() =>
        Assert.Equal([0, 0, 200, 200, 0, 0, 200, 200], Values(Of(2, 0, 200).Resize(2)));

    [Theory]
    [InlineData(0.5)]
    [InlineData(1 / 3.0)]
    [InlineData(1.25)]
    [InlineData(0.001)]
    public void One_color_stays_that_color(double factor) =>
        Assert.All(Of(7, [.. Enumerable.Repeat((byte)255, 77)]).Resize(factor).Pixels, part => Assert.Equal(255, part));

    [Fact]
    public void The_same_size_is_the_same_picture()
    {
        var picture = Of(2, 1, 2);
        Assert.Same(picture, picture.Resize(1));
    }
}
