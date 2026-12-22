using System.Text.Json;
using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class ToolArrangementTests
{
    private readonly ToolArrangement _arrangement = new(SampleTools.All);

    [Fact]
    public void Shows_everything_as_it_came()
    {
        Assert.Equal(SampleTools.All, _arrangement.All);
        Assert.Equal(SampleTools.All, _arrangement.Shown);
    }

    [Fact]
    public void Hides_a_tool_and_shows_it_again()
    {
        _arrangement.SetHidden(SampleTools.Dice, true);

        Assert.True(_arrangement.IsHidden(SampleTools.Dice));
        Assert.DoesNotContain(SampleTools.Dice, _arrangement.Shown);
        Assert.Contains(SampleTools.Dice, _arrangement.All);
        Assert.Equal(["dice"], _arrangement.Hidden);

        _arrangement.SetHidden(SampleTools.Dice, false);

        Assert.Equal(SampleTools.All, _arrangement.Shown);
        Assert.Empty(_arrangement.Hidden);
    }

    [Fact]
    public void With_other_tools_what_the_user_chose_stays_also_for_one_that_comes_back()
    {
        var others = SampleTools.All.Where(tool => tool.Id != "dice").ToArray();
        _arrangement.Change(SampleTools.Dice, "Cubes", ToolGroups.Mine, hidden: true);

        _arrangement.Use(others);

        Assert.Equal(others, _arrangement.All);
        Assert.Null(_arrangement.Find("dice"));

        _arrangement.Use(SampleTools.All);

        Assert.Equal("Cubes", _arrangement.Find("dice")!.Name);
        Assert.True(_arrangement.IsHidden(SampleTools.Dice));
    }

    [Fact]
    public void A_group_without_shown_tools_leaves_the_menu()
    {
        _arrangement.SetHidden(SampleTools.Distances, true);

        Assert.Equal([ToolGroups.Everyday], new ToolCatalog(ToolGroups.All, _arrangement.Shown).GroupsWithTools);
    }

    [Fact]
    public void Finds_a_renamed_tool_by_both_names()
    {
        _arrangement.Change(SampleTools.Dice, "  Lucky \n cubes ", ToolGroups.Everyday, hidden: false);

        var tool = _arrangement.Current(SampleTools.Dice);
        var search = new ToolSearch(_arrangement.Shown);

        Assert.Equal("Lucky cubes", tool.Name);
        Assert.Equal("Dice", _arrangement.Original(tool).Name);
        Assert.Equal(tool, search.Find("lucky")[0]);
        Assert.Equal(tool, search.Find("dice")[0]);
        Assert.Equal(tool, search.Find("roll")[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Dice")]
    public void Saves_no_name_that_says_nothing_new(string name)
    {
        _arrangement.Change(SampleTools.Dice, "Cubes", ToolGroups.Everyday, hidden: false);
        _arrangement.Change(SampleTools.Dice, name, ToolGroups.Everyday, hidden: false);

        Assert.Empty(_arrangement.Names);
        Assert.Equal("Dice", _arrangement.Current(SampleTools.Dice).Name);
    }

    [Fact]
    public void Puts_a_moved_tool_last_under_a_heading_of_its_own()
    {
        _arrangement.Change(SampleTools.Distances, "", ToolGroups.Everyday, hidden: false);

        var sections = new ToolCatalog(ToolGroups.All, _arrangement.Shown).SectionsIn(ToolGroups.Everyday);

        Assert.Equal(["Games", "Kitchen", "Moved here"], sections.Select(section => section.Name));
        Assert.Equal([SampleTools.Distances], sections[^1].Tools);
        Assert.Equal("everyday", _arrangement.Groups["miles-and-kilometers"]);
    }

    [Fact]
    public void Needs_no_heading_where_the_others_have_none()
    {
        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Text, hidden: false);

        var section = Assert.Single(new ToolCatalog(ToolGroups.All, _arrangement.Shown).SectionsIn(ToolGroups.Text));

        Assert.Null(section.Name);
        Assert.Equal([SampleTools.Distances, SampleTools.Dice], section.Tools);
    }

    [Fact]
    public void Goes_back_to_how_it_came()
    {
        _arrangement.Change(SampleTools.Dice, "Cubes", ToolGroups.Mine, hidden: true);
        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Everyday, hidden: false);

        Assert.Empty(_arrangement.Hidden);
        Assert.Empty(_arrangement.Names);
        Assert.Empty(_arrangement.Groups);
        Assert.Equal("Games", _arrangement.Current(SampleTools.Dice).Section);
    }

    [Fact]
    public void Survives_a_file_edited_by_hand()
    {
        _arrangement.Restore(
            [null!, "dice", "dice", "from-the-future"],
            new() { ["dice"] = null!, ["coin-flip"] = " ", ["from-the-future"] = "Later" },
            new() { ["dice"] = null!, ["coin-flip"] = "nowhere", ["tea-timer"] = "TEXT" },
            new() { ["dice"] = null!, ["coin-flip"] = "Hyper+K" });

        Assert.Equal(SampleTools.All.Count - 1, _arrangement.Shown.Count);
        Assert.Equal("Coin flip", _arrangement.Current(SampleTools.CoinFlip).Name);
        Assert.Equal(ToolGroups.Everyday, _arrangement.Current(SampleTools.CoinFlip).Group);
        Assert.Equal(ToolGroups.Text, _arrangement.Current(SampleTools.TeaTimer).Group);

        Assert.Null(_arrangement.ShortcutOf(SampleTools.Dice));
        Assert.Null(_arrangement.ShortcutOf(SampleTools.CoinFlip));

        _arrangement.SetHidden(SampleTools.Dice, false);

        Assert.Contains("from-the-future", _arrangement.Hidden);
        Assert.Equal("Later", _arrangement.Names["from-the-future"]);
    }

    [Fact]
    public void Leaves_what_was_saved_untouched()
    {
        string[] hidden = ["dice"];
        Dictionary<string, string> names = new() { ["dice"] = "Cubes" };
        _arrangement.Restore(hidden, names, [], []);

        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Mine, hidden: false);

        Assert.Equal(["dice"], hidden);
        Assert.Equal("Cubes", names["dice"]);
    }

    [Fact]
    public void Is_the_same_tool_under_another_name()
    {
        var renamed = SampleTools.Dice with { Name = "Cubes" };

        Assert.Equal(SampleTools.Dice, renamed);
        Assert.Equal(SampleTools.Dice.GetHashCode(), renamed.GetHashCode());
        Assert.NotEqual(SampleTools.Dice, SampleTools.CoinFlip);
    }

    [Fact]
    public void Reads_what_an_older_settings_file_leaves_out()
    {
        var settings = JsonSerializer.Deserialize("""{ "pinned": ["dice"] }""", SettingsJson.Readable.Settings)!;

        Assert.Empty(settings.Hidden);
        Assert.Empty(settings.Names);
        Assert.Empty(settings.Groups);
        Assert.Empty(settings.Shortcuts);
    }
}
