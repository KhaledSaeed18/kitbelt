namespace Kitbelt.Core.Tests;

public class ListSearchTests
{
    private static readonly ListSection[] Sections =
    [
        new("shop", "shop",
        [
            new("1", "node") { Mark = "Ports 3000, 9229", Detail = "node server.js", Numbers = [3000, 9229], ExactNumber = 4120 },
            new("2", "postgres") { Numbers = [5432] },
        ]),
        new("other", "Other programs", [new("3", "Code") { Detail = "Code.exe --support 5432", ExactNumber = 30004 }]),
    ];

    [Theory]
    [InlineData("", "1 2 3")]
    [InlineData("  ", "1 2 3")]
    [InlineData("3000", "1")]
    [InlineData("30", "1")]
    [InlineData("000", "")]
    [InlineData("port 3000", "1")]
    [InlineData(":3000", "1")]
    [InlineData("localhost:3000", "1")]
    [InlineData("http://127.0.0.1:3000/login?a=1", "1")]
    [InlineData("localhost:3000?a=1", "1")]
    [InlineData("http://localhost:3000#top", "1")]
    [InlineData("*:3000", "1")]
    [InlineData("[::1]:5432", "2")]
    [InlineData("5432", "2 3")]
    [InlineData("port 5432", "2")]
    [InlineData("4120", "1")]
    [InlineData("412", "")]
    [InlineData("30004", "3")]
    [InlineData("SERVER", "1")]
    [InlineData("shop", "1 2")]
    [InlineData("shop 54", "2")]
    [InlineData("code shop", "")]
    public void Finds_rows_with_every_word(string typed, string expected)
    {
        var found = ListSearch.Find(Sections, typed).SelectMany(section => section.Rows).Select(row => row.Id);

        Assert.Equal(expected, string.Join(' ', found));
    }

    [Theory]
    [InlineData("december 7", "a")]
    [InlineData("27", "b")]
    [InlineData("2", "")]
    public void A_whole_search_finds_a_number_in_a_name(string typed, string expected)
    {
        ListSection[] days = [new("days", "Per day", [new("a", "Monday, December 7"), new("b", "Sunday, December 27") { Detail = "2 in, 7 out" }])];

        var found = ListSearch.FindWhole(days, typed).SelectMany(section => section.Rows).Select(row => row.Id);

        Assert.Equal(expected, string.Join(' ', found));
    }

    [Theory]
    [InlineData("", "1 2 3")]
    [InlineData("3000", "1")]
    [InlineData("300", "")]
    [InlineData("port 300", "")]
    [InlineData("localhost:3000", "1")]
    [InlineData("5432", "2")]
    [InlineData("4120", "1")]
    [InlineData(":4120", "")]
    [InlineData("shop 5432", "2")]
    [InlineData("serv", "1")]
    public void A_whole_search_needs_whole_numbers(string typed, string expected)
    {
        var found = ListSearch.FindWhole(Sections, typed).SelectMany(section => section.Rows).Select(row => row.Id);

        Assert.Equal(expected, string.Join(' ', found));
    }

    [Fact]
    public void Finds_a_text_that_is_not_shown()
    {
        ListSection[] notes = [new("notes", "Notes", [new("a", "Trip") { FoundBy = "Train at 8, seat 61" }, new("b", "Shopping")])];

        Assert.Equal("a", Assert.Single(ListSearch.Find(notes, "seat")).Rows.Single().Id);
        Assert.Equal("a", Assert.Single(ListSearch.FindWhole(notes, "61")).Rows.Single().Id);
        Assert.Empty(ListSearch.Find(notes, "car"));
    }

    [Fact]
    public void Leaves_out_empty_sections() =>
        Assert.Equal("shop", Assert.Single(ListSearch.Find(Sections, "node")).Name);
}
