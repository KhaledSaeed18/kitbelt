using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class HomeToolsTests
{
    private readonly HomeTools _home = new(SampleTools.All);

    [Fact]
    public void Shows_the_tool_used_last_first()
    {
        _home.MarkUsed(SampleTools.Dice);
        _home.MarkUsed(SampleTools.CoinFlip);
        _home.MarkUsed(SampleTools.Dice);

        Assert.Equal([SampleTools.Dice, SampleTools.CoinFlip], _home.Recent);
    }

    [Fact]
    public void Shows_a_pinned_tool_only_once()
    {
        _home.MarkUsed(SampleTools.Dice);
        _home.SetPinned(SampleTools.Dice, true);

        Assert.Equal([SampleTools.Dice], _home.Pinned);
        Assert.Empty(_home.Recent);
    }

    [Fact]
    public void Shows_an_unpinned_tool_among_the_last_used_again()
    {
        _home.MarkUsed(SampleTools.Dice);
        _home.SetPinned(SampleTools.Dice, true);
        _home.SetPinned(SampleTools.Dice, false);

        Assert.Empty(_home.Pinned);
        Assert.Equal([SampleTools.Dice], _home.Recent);
    }

    [Fact]
    public void Forgets_the_oldest_tools()
    {
        var tools = Enumerable.Range(1, 30).Select(number => SampleTools.Make($"Lamp {number}", ToolGroups.Everyday)).ToArray();
        var home = new HomeTools(tools);

        foreach (var tool in tools)
        {
            home.MarkUsed(tool);
        }

        Assert.Equal(12, home.Recent.Count);
        Assert.Equal("Lamp 30", home.Recent[0].Name);
    }

    [Fact]
    public void Takes_over_what_was_saved()
    {
        _home.Restore(["tea-timer", "dice", "dice"], ["coin-flip", "dice"]);

        Assert.Equal([SampleTools.TeaTimer, SampleTools.Dice], _home.Pinned);
        Assert.Equal([SampleTools.CoinFlip], _home.Recent);
    }

    [Fact]
    public void Skips_null_in_a_file_edited_by_hand()
    {
        _home.Restore([null!, "dice"], [null!, "coin-flip"]);

        Assert.Equal([SampleTools.Dice], _home.Pinned);
        Assert.Equal([SampleTools.CoinFlip], _home.Recent);
    }

    [Fact]
    public void Keeps_the_pin_of_a_tool_it_does_not_have()
    {
        _home.Restore(["from-the-future", "dice"], []);
        _home.SetPinned(SampleTools.CoinFlip, true);

        Assert.Equal([SampleTools.Dice, SampleTools.CoinFlip], _home.Pinned);
        Assert.Equal(["from-the-future", "dice", "coin-flip"], _home.PinnedIds);
    }

    [Theory]
    [InlineData("dice", "tea-timer", "coin-flip,gone,tea-timer,dice")]
    [InlineData("tea-timer", "dice", "tea-timer,dice,coin-flip,gone")]
    [InlineData("dice", "coin-flip", "coin-flip,dice,gone,tea-timer")]
    [InlineData("dice", "dice", "dice,coin-flip,gone,tea-timer")]
    [InlineData("dice", "dice-tower", "dice,coin-flip,gone,tea-timer")]
    public void Moves_a_pinned_tool_to_the_place_of_another(string tool, string place, string order)
    {
        _home.Restore(["dice", "coin-flip", "gone", "tea-timer"], []);
        _home.Move(Find(tool), Find(place));

        Assert.Equal(order.Split(','), _home.PinnedIds);

        static Tool Find(string id) => SampleTools.All.Single(tool => tool.Id == id);
    }

    [Fact]
    public void Keeps_the_pin_of_a_hidden_tool()
    {
        _home.Restore(["dice", "coin-flip"], ["tea-timer"]);
        _home.Use([SampleTools.CoinFlip]);

        Assert.Equal([SampleTools.CoinFlip], _home.Pinned);
        Assert.Empty(_home.Recent);

        _home.Use(SampleTools.All);

        Assert.Equal([SampleTools.Dice, SampleTools.CoinFlip], _home.Pinned);
        Assert.Equal([SampleTools.TeaTimer], _home.Recent);
    }
}
