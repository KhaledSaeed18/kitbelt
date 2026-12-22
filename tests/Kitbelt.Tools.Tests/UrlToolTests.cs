using Kitbelt.Core;
using Kitbelt.Tools.Url;

namespace Kitbelt.Tools.Tests;

public class UrlToolTests
{
    private const string Address = "A whole web address";

    [Theory]
    [InlineData("hello world", "hello%20world")]
    [InlineData("a&b=c/d?e#f", "a%26b%3Dc%2Fd%3Fe%23f")]
    [InlineData("100%", "100%25")]
    [InlineData("-._~", "-._~")]
    [InlineData("!*'()", "%21%2A%27%28%29")]
    [InlineData("Grüße", "Gr%C3%BC%C3%9Fe")]
    [InlineData("👋", "%F0%9F%91%8B")]
    [InlineData("line\nnext", "line%0Anext")]
    public void Encodes_a_value(string text, string encoded)
    {
        var result = Run(text);

        Assert.Equal(encoded, result.Text);
        Assert.Equal("Encoded", result.Note);
    }

    [Fact]
    public void Encodes_spaces_as_plus_when_asked() =>
        Assert.Equal("a+b%2Bc", Run("a b+c", spaces: "+, as forms send them").Text);

    [Theory]
    [InlineData("https://example.com/über straße?q=ä&x=1#top", "https://example.com/%C3%BCber%20stra%C3%9Fe?q=%C3%A4&x=1#top")]
    [InlineData("https://example.com/a b?q=a+b", "https://example.com/a%20b?q=a+b")]
    [InlineData("https://example.com/a%20b c", "https://example.com/a%20b%20c")]
    [InlineData("https://example.com/{id}|\"x\"", "https://example.com/%7Bid%7D%7C%22x%22")]
    public void Encodes_a_whole_address_and_keeps_its_shape(string text, string encoded) =>
        Assert.Equal(encoded, Run(text, part: Address, way: "Encode").Text);

    [Fact]
    public void Encodes_spaces_in_an_address_as_percent_20_always() =>
        Assert.Equal("a%20b", Run("a b", part: Address, spaces: "+, as forms send them").Text);

    [Theory]
    [InlineData("hello%20world", "hello world")]
    [InlineData("Gr%C3%BC%C3%9Fe", "Grüße")]
    [InlineData("gr%c3%bc%c3%9fe", "grüße")]
    [InlineData("%F0%9F%91%8B", "👋")]
    [InlineData("q=a+b%2Bc", "q=a b+c")]
    [InlineData("https://example.com/c++/x?q=a+b%21", "https://example.com/c++/x?q=a b!")]
    [InlineData("/c++/%20x", "/c++/ x")]
    [InlineData("Grüße%20aus", "Grüße aus")]
    public void Decodes_by_itself(string text, string decoded)
    {
        var result = Run(text);

        Assert.Equal(decoded, result.Text);
        Assert.Equal("Decoded", result.Note);
    }

    [Fact]
    public void Decodes_once()
    {
        Assert.Equal("%20", Run("%2520").Text);
        Assert.Equal("%2520", Run("%20", way: "Encode").Text);
    }

    [Fact]
    public void Reads_old_pages_as_latin1()
    {
        var result = Run("caf%E9+cr%E8me");

        Assert.Equal("café crème", result.Text);
        Assert.Equal("Decoded, as Latin-1", result.Note);
    }

    [Theory]
    [InlineData("50% off")]
    [InlineData("a+b")]
    [InlineData("hello world")]
    [InlineData("%zz %20")]
    public void Takes_text_without_clear_escapes_as_text_to_encode(string text) =>
        Assert.Equal("Encoded", Run(text).Note);

    [Theory]
    [InlineData("50% off", 2)]
    [InlineData("%2", 0)]
    [InlineData("a%20b%g1", 5)]
    public void Points_at_a_lone_percent_when_told_to_decode(string text, int position)
    {
        var problem = Run(text, way: "Decode").Problem;

        Assert.Equal("A % needs two of 0-9 and A-F after it. On its own, it is written as %25.", problem?.Message);
        Assert.Equal(position, problem?.Position);
    }

    [Theory]
    [InlineData("Grüße aus Köln 👋 & more = 100%")]
    [InlineData("https://example.com/search?q=a b&lang=de")]
    [InlineData("line one\nline two")]
    public void Comes_back_the_same(string text) => Assert.Equal(text, Run(Run(text).Text).Text);

    [Fact]
    public void Gives_nothing_for_nothing() => Assert.Equal("", Run("").Text);

    [Theory]
    [InlineData("mailto:a+b@c.d?subject=x%20y+z", "mailto:a+b@c.d?subject=x y+z")]
    [InlineData("tel:+1%20555", "tel:+1 555")]
    public void Keeps_a_plus_in_mail_addresses_and_phone_numbers(string text, string expected) =>
        Assert.Equal(expected, Run(text).Text);

    private static TextResult Run(
        string text,
        string way = "Decide by itself",
        string part = "One value, such as a search term",
        string spaces = "%20") =>
        UrlTool.Tool.Run(new TextInput(text, "", new Dictionary<string, string>
        {
            ["way"] = way,
            ["part"] = part,
            ["spaces"] = spaces,
        }));
}
