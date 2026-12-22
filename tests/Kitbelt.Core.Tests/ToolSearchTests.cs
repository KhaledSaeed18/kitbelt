using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class ToolSearchTests
{
    private readonly ToolSearch _search = new(SampleTools.All);

    [Theory]
    [InlineData("Dice", "Dice")]
    [InlineData("dice", "Dice")]
    [InlineData("  DICE ", "Dice")]
    [InlineData("dicet", "Dice tower")]
    [InlineData("coinflip", "Coin flip")]
    [InlineData("flip", "Coin flip")]
    [InlineData("toss", "Coin flip")]
    [InlineData("tails heads", "Coin flip")]
    [InlineData("kettle", "Tea timer")]
    [InlineData("ket", "Tea timer")]
    [InlineData("brew timer", "Tea timer")]
    [InlineData("kitchen", "Tea timer")]
    [InlineData("kilometers to miles", "Miles and kilometers")]
    [InlineData("cafe", "Miles and kilometers")]
    [InlineData("imer", "Tea timer")]
    public void Puts_the_best_match_first(string typed, string name) =>
        Assert.Equal(name, _search.Find(typed)[0].Name);

    [Fact]
    public void Survives_a_tool_that_fails_on_a_text()
    {
        TextTool Make(string id, Func<string, bool> fits) => new()
        {
            Id = id, Name = id, Description = id, Group = ToolGroups.Text, Icon = "\uE8A5", InputHint = "",
            Fits = fits, Run = _ => TextResult.Empty,
        };

        var search = new ToolSearch([Make("broken", _ => throw new InvalidOperationException()), Make("fine", _ => true)]);

        Assert.Equal("fine", Assert.Single(search.FindFor("text")).Id);
    }

    [Theory]
    [InlineData("ketle", "Tea timer")]
    [InlineData("kettel", "Tea timer")]
    [InlineData("kettlle", "Tea timer")]
    [InlineData("kattle", "Tea timer")]
    [InlineData("tiemr", "Tea timer")]
    [InlineData("ktt", "Tea timer")]
    [InlineData("kte", "Tea timer")]
    public void Forgives_one_wrong_letter(string typed, string name) =>
        Assert.Equal(name, Assert.Single(_search.Find(typed)).Name);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?!")]
    [InlineData("xyz")]
    [InlineData("kat")]
    [InlineData("ekt")]
    [InlineData("kex")]
    [InlineData("kt")]
    [InlineData("dice kettle")]
    [InlineData("zz\ud83d")]
    public void Finds_nothing_when_nothing_fits(string typed) => Assert.Empty(_search.Find(typed));

    [Fact]
    public void Shows_no_more_than_fits_the_panel()
    {
        var many = Enumerable.Range(1, 20).Select(number => SampleTools.Make($"Lamp {number}", ToolGroups.Everyday));

        Assert.Equal(ToolSearch.MaxResults, new ToolSearch(many).Find("lamp").Count);
    }
}
