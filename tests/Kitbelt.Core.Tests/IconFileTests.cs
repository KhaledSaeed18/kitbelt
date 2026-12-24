namespace Kitbelt.Core.Tests;

public class IconFileTests
{
    [Fact]
    public void An_entry_is_upside_down_with_its_real_colors_and_a_mask()
    {
        // Above: red, half see-through, and clear. Below: solid blue twice.
        var entry = IconFile.Entry(new("test", [0, 0, 128, 128, 0, 0, 0, 0, 255, 0, 0, 255, 255, 0, 0, 255], 2, 2));

        Assert.Equal((40, 2, 4), (BitConverter.ToInt32(entry), BitConverter.ToInt32(entry, 4), BitConverter.ToInt32(entry, 8)));
        Assert.Equal([255, 0, 0, 255, 255, 0, 0, 255, 0, 0, 255, 128, 0, 0, 0, 0], entry[40..56]);
        Assert.Equal([0, 0, 0, 0, 0x40, 0, 0, 0], entry[56..]);
    }

    [Fact]
    public void The_file_says_where_every_size_is()
    {
        var file = IconFile.Write([new("a", [], 16, 16), new("b", [], 256, 256)], [[1, 2, 3], [4, 5]]);

        Assert.Equal([0, 0, 1, 0, 2, 0], file[..6]);
        Assert.Equal((16, 0), (file[6], file[22]));
        Assert.Equal((3, 38), (BitConverter.ToInt32(file, 14), BitConverter.ToInt32(file, 18)));
        Assert.Equal((2, 41), (BitConverter.ToInt32(file, 30), BitConverter.ToInt32(file, 34)));
        Assert.Equal([1, 2, 3, 4, 5], file[38..]);
    }
}
