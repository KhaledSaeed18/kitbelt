namespace Kitbelt.Core.Tests;

public class CombinedSearchTests
{
    private readonly CombinedSearch _search = new(SampleTools.All,
    [
        SearchResult.Of(new InstalledApp("Dice", "dice.app")),
        SearchResult.Of(new InstalledApp("Kettle Studio Code", "studio")),
        SearchResult.OfProject("kettle-shop", @"C:\code\kettle-shop\"),
        SearchResult.OfLink("Board", "https://tea.example/board"),
    ], FileNames.None);

    [Theory]
    [InlineData("dice", "Dice", "Dice", "Dice tower")]
    [InlineData("ksc", "Kettle Studio Code")]
    [InlineData("studio", "Kettle Studio Code")]
    [InlineData("board", "Board")]
    [InlineData("example", "Board")]
    [InlineData("bord", "Board")]
    [InlineData("nothing like it")]
    [InlineData(" ")]
    public void Puts_all_in_one_list(string typed, params string[] names) =>
        Assert.Equal(names, _search.Find(typed).Select(result => result.Name));

    [Fact]
    public void A_tool_comes_before_something_that_fits_as_well()
    {
        var found = _search.Find("dice");

        Assert.NotNull(found[0].Tool);
        Assert.Equal((null, @"shell:AppsFolder\dice.app"), (found[1].Tool, found[1].Target));
    }

    [Fact]
    public void A_whole_other_word_comes_before_the_start_of_a_name() =>
        Assert.Equal(["Tea timer", "Kettle Studio Code", "kettle-shop"], _search.Find("kettle").Select(result => result.Name));
}
