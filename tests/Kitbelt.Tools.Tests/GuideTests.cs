using Kitbelt.Tools.Rulers;

namespace Kitbelt.Tools.Tests;

public class GuideTests
{
    [Theory]
    [InlineData("x 320, y 96", "x 320, y 96")]
    [InlineData("y96;X:320\nx = 12px", "x 12, x 320, y 96")]
    [InlineData("x 5 on screen 2, y 9, x 5", "x 5, y 9, x 5 on screen 2")]
    [InlineData("x 7, x 7, x 7 on screen 1", "x 7")]
    [InlineData("  ,, ", "")]
    public void Reads_guides_and_writes_them_in_order(string typed, string written) =>
        Assert.Equal(written, Guide.Write(Guide.Read(typed)));

    [Theory]
    [InlineData("z 5")]
    [InlineData("x")]
    [InlineData("x -5")]
    [InlineData("x 1.5")]
    [InlineData("x 123456")]
    [InlineData("x 5 on screen 0")]
    [InlineData("x 5 y 6")]
    public void Says_which_part_is_wrong(string typed)
    {
        var mistake = Assert.Throws<FormatException>(() => Guide.Read($"y 1, {typed}"));
        Assert.Contains($"“{typed}”", mistake.Message);
    }

    [Fact]
    public void Has_a_limit()
    {
        Assert.Equal(100, Guide.Read(string.Join(',', Enumerable.Range(0, 100).Select(at => $"x {at}"))).Count);
        Assert.Throws<FormatException>(() => Guide.Read(string.Join(',', Enumerable.Range(0, 101).Select(at => $"x {at}"))));
    }
}
