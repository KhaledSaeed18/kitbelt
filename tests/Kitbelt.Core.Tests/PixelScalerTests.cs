namespace Kitbelt.Core.Tests;

public class PixelScalerTests
{
    [Fact]
    public void One_color_stays_as_it_is()
    {
        byte[] pixels = [.. Enumerable.Repeat((byte[])[1, 2, 3, 0], 6).SelectMany(pixel => pixel)];

        var large = PixelScaler.Enlarge(pixels, 3, 2, 3, 5);

        Assert.Equal((9 + 10) * (6 + 10) * 4, large.Length);
        Assert.All(large.Chunk(4), pixel => Assert.Equal([1, 2, 3, 0], pixel));
    }

    [Fact]
    public void Between_two_pixels_it_goes_from_one_to_the_other()
    {
        byte[] pixels = [0, 0, 0, 0, 200, 200, 200, 0];

        Assert.Equal([0, 50, 150, 200], PixelScaler.Enlarge(pixels, 2, 1, 2, 0).Chunk(4).Take(4).Select(pixel => pixel[0]));
    }

    [Fact]
    public void Factor_one_without_an_edge_changes_nothing()
    {
        var pixels = new byte[7 * 5 * 4];
        new Random(1).NextBytes(pixels);

        Assert.Equal(pixels, PixelScaler.Enlarge(pixels, 7, 5, 1, 0));
    }
}
