using Kitbelt.Core;
using Kitbelt.Tools.Measure;

namespace Kitbelt.Tools.Tests;

public class MeasureToolTests
{
    private static readonly IReadOnlyList<string> Units = MeasureTool.Tool.Options[0].Choices;

    [Fact]
    public void Copies_the_size_and_lists_the_rest()
    {
        var result = Read(new ScreenArea(5, 5, 300, 400), 1.25, Units[0]);

        Assert.Equal("300 × 400", result.Text);
        Assert.Equal(["300 × 400", "300", "400", "500"], result.Values.Select(value => value.Text));
    }

    [Theory]
    [InlineData(1.25, "100 × 32")]
    [InlineData(1.5, "83.33 × 26.67")]
    [InlineData(1, "125 × 40")]
    public void Can_count_as_if_the_screen_had_no_scaling(double scale, string size) =>
        Assert.Equal(size, Read(new ScreenArea(0, 0, 125, 40), scale, Units[1]).Text);

    [Fact]
    public void Before_the_first_corner_it_says_what_to_do()
    {
        var result = Read(null, 1, Units[0]);

        Assert.Contains("Drag", result.Text);
        Assert.Empty(result.Values);
    }

    private static ScreenResult Read(ScreenArea? area, double scale, string unit) =>
        MeasureTool.Tool.Read(
            new ScreenSpot(new Black(), area?.Right - 1 ?? 0, area?.Bottom - 1 ?? 0)
            {
                First = area is { } marked ? (marked.Left, marked.Top) : null,
                Scale = scale,
            },
            new Dictionary<string, string> { ["unit"] = unit });

    private sealed class Black : IScreenPicture
    {
        public Rgb this[int x, int y] => new(0, 0, 0);
    }
}
