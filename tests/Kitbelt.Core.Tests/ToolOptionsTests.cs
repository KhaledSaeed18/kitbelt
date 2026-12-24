namespace Kitbelt.Core.Tests;

public class ToolOptionsTests
{
    private static readonly ToolOption Indent = new("indent", "Indent", "2 spaces", "4 spaces", "Tabs");

    private static readonly TextTool Json = new()
    {
        Id = "json",
        Name = "JSON",
        Description = "Format JSON",
        Group = ToolGroups.Text,
        Icon = "\uE943",
        InputHint = "Paste JSON",
        Options = [Indent],
        Run = input => new TextResult(input.Text),
    };

    private readonly ToolOptions _options = new();

    [Fact]
    public void Starts_with_the_first_choice() => Assert.Equal("2 spaces", _options.Of(Json)["indent"]);

    [Fact]
    public void Saves_a_choice()
    {
        var changed = 0;
        _options.Changed += () => changed++;

        _options.Choose(Json, Indent, "Tabs");

        Assert.Equal("Tabs", _options.Of(Json)["indent"]);
        Assert.Equal("Tabs", _options.Saved["json"]["indent"]);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Does_not_save_the_default()
    {
        _options.Choose(Json, Indent, "Tabs");
        _options.Choose(Json, Indent, "2 spaces");

        Assert.Empty(_options.Saved);
    }

    [Fact]
    public void Does_not_change_what_it_was_given()
    {
        var saved = new Dictionary<string, Dictionary<string, string>> { ["json"] = new() { ["indent"] = "Tabs" } };
        _options.Restore(saved);

        _options.Choose(Json, Indent, "4 spaces");

        Assert.Equal("Tabs", saved["json"]["indent"]);
    }

    [Theory]
    [InlineData("tabs", "Tabs")]
    [InlineData("3 spaces", "2 spaces")]
    public void Forgives_what_was_typed_by_hand(string written, string expected)
    {
        _options.Restore(new() { ["json"] = new() { ["indent"] = written } });

        Assert.Equal(expected, _options.Of(Json)["indent"]);
    }

    [Fact]
    public void Survives_null_in_a_file_edited_by_hand()
    {
        _options.Restore(new() { ["json"] = null!, ["later"] = null! });
        _options.Choose(Json, Indent, "Tabs");

        Assert.Equal("Tabs", _options.Of(Json)["indent"]);
    }

    [Fact]
    public void Tells_whether_the_options_of_a_tool_changed()
    {
        var before = _options.Of(Json);

        _options.Restore(new() { ["later"] = new() { ["size"] = "big" } });
        Assert.True(ToolOptions.AreSame(before, _options.Of(Json)));

        _options.Choose(Json, Indent, "Tabs");
        Assert.False(ToolOptions.AreSame(before, _options.Of(Json)));
    }

    [Fact]
    public void Keeps_options_of_tools_it_does_not_know()
    {
        _options.Restore(new() { ["later"] = new() { ["size"] = "big" } });

        _options.Choose(Json, Indent, "Tabs");

        Assert.Equal("big", _options.Saved["later"]["size"]);
    }
}
