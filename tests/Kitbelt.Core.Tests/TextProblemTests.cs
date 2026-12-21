using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class TextProblemTests
{
    private static readonly TextTool Echo = new()
    {
        Id = "echo",
        Name = "Echo",
        Description = "Gives back what it gets",
        Group = ToolGroups.Text,
        Icon = "\uE8A5",
        InputHint = "Anything",
        Field = new("pattern", "Pattern", "Not used"),
        Run = input => new TextResult(input.Text),
    };

    [Theory]
    [InlineData(0, "Line 1, character 1")]
    [InlineData(2, "Line 1, character 3")]
    [InlineData(3, "Line 2, character 1")]
    [InlineData(99, "Line 2, character 3")]
    public void Says_the_line_and_the_character(int position, string place) =>
        Assert.Equal(place, new TextProblem("", position).PlaceIn(Echo, "ab\ncd"));

    [Fact]
    public void Says_when_it_is_in_the_field() =>
        Assert.Equal("Pattern, character 2", new TextProblem("", 1, InField: true).PlaceIn(Echo, ""));

    [Fact]
    public void Has_no_place_when_it_is_about_all() =>
        Assert.Null(new TextProblem("", 0) { IsAboutAll = true }.PlaceIn(Echo, "a"));
}
