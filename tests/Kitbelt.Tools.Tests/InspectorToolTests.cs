using Kitbelt.Core;
using Kitbelt.Tools.Inspect;

namespace Kitbelt.Tools.Tests;

public class InspectorToolTests
{
    // Two buttons next to each other, a text in the first one, and a link below in a box of its own.
    private static readonly ScreenPart[] Parts =
    [
        new("window", "Test", "", new(0, 0, 400, 300)),
        new("group", "", "", new(20, 20, 206, 32)),
        new("button", "Save", "save", new(20, 20, 100, 32)),
        new("text", "Save", "", new(52, 26, 36, 20)),
        new("button", "Cancel", "", new(136, 20, 90, 32)),
        new("region", "", "", new(20, 100, 300, 80)),
        new("link", "A link", "", new(44, 124, 40, 21)),
    ];

    [Fact]
    public void Says_size_role_name_and_id()
    {
        var result = Read(22, 22);

        Assert.Equal(("100 × 32", "button Save"), (result.Text, result.Remark));
        Assert.Equal(new ScreenArea(20, 20, 100, 32), result.Marked);
        Assert.Equal("save", Value(result, "Id"));
        Assert.Equal("button", Value(result, "Role"));
    }

    [Fact]
    public void A_gap_goes_to_the_neighbor_or_to_the_edge_around()
    {
        var result = Read(22, 22);

        Assert.Equal("16 to button Cancel", Value(result, "Right"));
        Assert.Equal("20 to the edge of window Test", Value(result, "Left"));
        Assert.Equal("20 to the edge of window Test", Value(result, "Above"));
        Assert.Equal("48 to region", Value(result, "Below"));
        Assert.Contains(result.Gaps, gap => gap is { Text: "16", Line: { Left: 120, Width: 16, Height: 1 } });
    }

    [Fact]
    public void Inside_of_a_part_the_gaps_are_its_padding()
    {
        var result = Read(60, 130);

        Assert.Equal("A link", Value(result, "Name"));
        Assert.Equal("24 to the edge of region", Value(result, "Left"));
        Assert.Equal("24 to the edge of region", Value(result, "Above"));
    }

    [Fact]
    public void The_smallest_part_there_is_meant() => Assert.Equal("36 × 20", Read(60, 30).Text);

    [Fact]
    public void Of_two_in_the_same_place_the_inner_one_is_meant() =>
        Assert.Equal("list item", Value(Read(5, 5, [new("list", "", "", new(0, 0, 9, 9)), new("list item", "", "", new(0, 0, 9, 9))]), "Role"));

    [Fact]
    public void Two_that_touch_have_no_gap_and_no_line()
    {
        var result = Read(5, 5, [new("tab", "One", "", new(0, 0, 10, 10)), new("tab", "Two", "", new(10, 0, 10, 10))]);

        Assert.Equal("0 to tab Two", Value(result, "Right"));
        Assert.Empty(result.Gaps);
    }

    [Fact]
    public void Sizes_and_gaps_can_be_counted_as_in_css()
    {
        var result = Read(22, 22, Parts, "Pixels at 100% scaling, as in CSS", 2);

        Assert.Equal("50 × 16", result.Text);
        Assert.Equal("8 to button Cancel", Value(result, "Right"));
        Assert.Contains(result.Gaps, gap => gap.Text == "8");
    }

    [Fact]
    public void Without_a_part_there_is_nothing_to_copy()
    {
        Assert.Equal("Nothing is described here", Read(5, 5, []).Problem);
        Assert.Equal("", Read(5, 5, []).Text);
    }

    [Theory]
    [InlineData(true, "still reading")]
    [InlineData(false, "only the window")]
    public void A_window_that_says_nothing_still_has_a_size(bool isReading, string remark)
    {
        var spot = new ScreenSpot(new Black(), 5, 5) { Parts = isReading ? null : [], Window = new(0, 0, 400, 300), Scale = 2 };

        var result = InspectorTool.Tool.Read(spot, new Dictionary<string, string> { ["unit"] = "Pixels of the screen" });

        Assert.Equal("400 × 300", result.Text);
        Assert.Null(result.Problem);
        Assert.Contains(remark, result.Remark);
        Assert.Equal(spot.Window, result.Marked);
        Assert.Equal("window", Value(result, "Role"));
    }

    [Fact]
    public void A_long_name_with_many_lines_becomes_a_short_one()
    {
        var name = Value(Read(1, 1, [new("text", $"One\r\n  two {new string('x', 5000)}", "", new(0, 0, 9, 9))]), "Name");

        Assert.StartsWith("One two xxx", name);
        Assert.Equal(201, name.Length);
    }

    private static ScreenResult Read(int x, int y) => Read(x, y, Parts);

    private static ScreenResult Read(int x, int y, ScreenPart[]? parts, string unit = "Pixels of the screen", double scale = 1) =>
        InspectorTool.Tool.Read(
            new ScreenSpot(new Black(), x, y) { Parts = parts, Scale = scale },
            new Dictionary<string, string> { ["unit"] = unit });

    private static string Value(ScreenResult result, string name) => result.Values.Single(value => value.Name == name).Text;

    private sealed class Black : IScreenPicture
    {
        public Rgb this[int x, int y] => new(0, 0, 0);
    }
}
