using Kitbelt.Tools.UrlParts;

namespace Kitbelt.Tools.Tests;

public class UrlPartsToolTests
{
    [Fact]
    public void Shows_every_part()
    {
        var ran = UrlPartsTool.Tool.With("https://ann:pass@Shop.Example:8080/caf%C3%A9/a+b?q=red+shoes%21&size=42&sale&next=%2Fhome%3Fa%3D1#top%20part\n");

        Assert.Equal(
            """
            Scheme    https
            User      ann
            Password  yes, in plain text
            Host      shop.example
            Port      8080
            Path      /café/a+b
            Fragment  top part

            q    = red shoes!
            size = 42
            sale
            next = /home?a=1
            """.ReplaceLineEndings("\n"),
            ran.Text);
        Assert.Equal("4 parameters", ran.Note);
    }

    [Theory]
    [InlineData("example.com/a", "Host  example.com\nPath  /a")]
    [InlineData("localhost:3000/a", "Host  localhost\nPort  3000\nPath  /a")]
    [InlineData("http://[::1]:80/", "Scheme  http\nHost    [::1]\nPort    80\nPath    /")]
    [InlineData("https://example.com", "Scheme  https\nHost    example.com\nPort    443, as usual")]
    [InlineData("/search?q=1", "Path  /search\n\nq = 1")]
    [InlineData("?a=1&a=2", "a = 1\na = 2")]
    [InlineData("mailto:me@example.com?subject=Hi%20there", "Scheme  mailto\nPath    me@example.com\n\nsubject = Hi there")]
    [InlineData("https://xn--caf-dma.example/", "Scheme  https\nHost    café.example, sent as xn--caf-dma.example\nPort    443, as usual\nPath    /")]
    [InlineData("https://a.example/?q=100%", "Scheme  https\nHost    a.example\nPort    443, as usual\nPath    /\n\nq = 100%")]
    public void Reads_other_addresses(string address, string parts) => Assert.Equal(parts, UrlPartsTool.Tool.With(address).Text);

    [Fact]
    public void Says_where_a_space_is() =>
        Assert.Equal(20, UrlPartsTool.Tool.With(" https://a.example/b c").Problem?.Position);
}
