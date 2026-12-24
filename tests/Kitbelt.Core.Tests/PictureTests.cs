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
        Assert.Same(picture, picture.ResizeSmoothly(2, 1));
    }

    [Fact]
    public void Smaller_is_the_same_in_both_ways() =>
        Assert.Equal(Of(4, 0, 100, 200, 90).Resize(0.5).Pixels, Of(4, 0, 100, 200, 90).ResizeSmoothly(2, 1).Pixels);

    [Fact]
    public void Smooth_has_no_steps_and_keeps_one_color()
    {
        var larger = Values(Of(4, 0, 0, 200, 200).ResizeSmoothly(16, 1));

        Assert.Equal((0, 200), (larger[0], larger[15]));
        Assert.True(larger[7] is > 40 and < 100 && larger[8] is > 100 and < 160);
        Assert.All(Of(3, 77, 77, 77, 77, 77, 77).ResizeSmoothly(10, 7).Pixels, part => Assert.Equal(77, part));
    }

    [Fact]
    public void A_smooth_edge_is_never_brighter_than_it_is_solid()
    {
        var edge = new Picture("test", [0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 255, 9, 9, 9, 255], 4, 1).ResizeSmoothly(23, 1).Pixels;

        Assert.All(Enumerable.Range(0, edge.Length), at => Assert.True(edge[at] <= edge[at | 3]));
    }

    [Fact]
    public void A_color_shows_behind_what_is_clear() =>
        Assert.Equal(
            [30, 20, 10, 255, 65, 70, 75, 255],
            new Picture("test", [0, 0, 0, 0, 50, 60, 70, 128], 2, 1).On(new(10, 20, 30)).Pixels);

    [Fact]
    public void Reaches_as_far_as_its_last_visible_pixel()
    {
        Assert.Equal(Math.Sqrt(0.5), Of(4, [.. Enumerable.Repeat((byte)9, 16)]).Reach, 6);
        // Only the four pixels in the middle can be seen.
        Assert.Equal(Math.Sqrt(2) / 4, Of(4, 0, 0, 0, 0, 0, 9, 9, 0, 0, 9, 9, 0, 0, 0, 0, 0).Reach, 6);
        Assert.Equal(0, Of(2, 0, 0).Reach);
    }

    [Fact]
    public void In_a_square_it_keeps_its_shape_and_stays_in_the_middle()
    {
        var square = Of(4, 9, 9, 9, 9, 9, 9, 9, 9).InSquare(4);
        Assert.Equal([0, 0, 0, 0, 9, 9, 9, 9, 9, 9, 9, 9, 0, 0, 0, 0], Values(square));

        var half = Of(2, 9, 9, 9, 9).InSquare(8, 0.5);
        Assert.Equal((8, 8), (half.Width, half.Height));
        Assert.Equal(16, Values(half).Count(value => value == 9));
        Assert.Equal(9, Values(half)[(2 * 8) + 2]);
    }

    [Fact]
    public void On_white_nothing_is_see_through()
    {
        var picture = new Picture("test", [0, 0, 0, 0, 50, 60, 70, 100, 1, 2, 3, 255], 3, 1);

        Assert.True(picture.IsSeeThrough);
        Assert.False(picture.OnWhite().IsSeeThrough);
        Assert.Equal([255, 255, 255, 255, 205, 215, 225, 255, 1, 2, 3, 255], picture.OnWhite().Pixels);
    }
}
