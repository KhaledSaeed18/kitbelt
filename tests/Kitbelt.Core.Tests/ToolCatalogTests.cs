using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class ToolCatalogTests
{
    private readonly ToolCatalog _catalog = new(ToolGroups.All, SampleTools.All);

    [Fact]
    public void Sections_keep_the_order_of_the_tool_list()
    {
        var sections = _catalog.SectionsIn(ToolGroups.Everyday);

        Assert.Equal(["Games", "Kitchen"], sections.Select(section => section.Name));
        Assert.Equal([SampleTools.DiceTower, SampleTools.Dice, SampleTools.CoinFlip], sections[0].Tools);
    }

    [Fact]
    public void Tools_without_a_section_share_one_without_a_name()
    {
        var section = Assert.Single(_catalog.SectionsIn(ToolGroups.Text));

        Assert.Null(section.Name);
        Assert.Equal([SampleTools.Distances], section.Tools);
    }

    [Fact]
    public void A_group_can_be_empty() => Assert.Empty(_catalog.SectionsIn(ToolGroups.Mine));

    [Fact]
    public void The_menu_leaves_out_empty_groups() =>
        Assert.Equal([ToolGroups.Text, ToolGroups.Everyday], _catalog.GroupsWithTools);

    [Fact]
    public void Screen_readers_hear_only_the_name() => Assert.Equal("Dice", $"{SampleTools.Dice}");

    [Fact]
    public void Two_tools_cannot_share_an_id() =>
        Assert.Throws<ArgumentException>(() => new ToolCatalog(ToolGroups.All, [SampleTools.Dice, SampleTools.Dice]));

    [Fact]
    public void A_tool_cannot_be_outside_the_menu() =>
        Assert.Throws<ArgumentException>(() => new ToolCatalog([ToolGroups.Text], [SampleTools.Dice]));
}
