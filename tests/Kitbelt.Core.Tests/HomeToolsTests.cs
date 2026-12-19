using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class HomeToolsTests
{
    private readonly HomeTools _home = new();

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
        var tools = Enumerable.Range(1, 30).Select(number => SampleTools.Make($"Lamp {number}", ToolGroups.Everyday));

        foreach (var tool in tools)
        {
            _home.MarkUsed(tool);
        }

        Assert.Equal(12, _home.Recent.Count);
        Assert.Equal("Lamp 30", _home.Recent[0].Name);
    }
}
