using Kitbelt.Tools.Html;

namespace Kitbelt.Tools.Tests;

public class HtmlToolTests
{
    [Theory]
    [InlineData("<a href=\"x\">Tom & Jerry's</a>", "&lt;a href=&quot;x&quot;&gt;Tom &amp; Jerry&#39;s&lt;/a&gt;")]
    [InlineData("café\u00A0😀", "café&nbsp;😀")]
    [InlineData("R&D; fun", "R&amp;D; fun")]
    public void Encodes(string text, string html)
    {
        var ran = HtmlTool.Tool.With(text);

        Assert.Equal((html, "Encoded"), (ran.Text, ran.Note));
        Assert.Equal((text, "Decoded"), (HtmlTool.Tool.With(html).Text, HtmlTool.Tool.With(html).Note));
    }

    [Theory]
    [InlineData("&copy; 2026 &#8364;5 &#x1F600; &eacute;", "© 2026 €5 😀 é")]
    [InlineData("a &amp;amp; b", "a &amp; b")]
    [InlineData("&lt;b&gt; &nope; & x", "<b> &nope; & x")]
    public void Decodes(string html, string text) => Assert.Equal(text, HtmlTool.Tool.With(html).Text);

    [Fact]
    public void Writes_numbers_when_asked() =>
        Assert.Equal("caf&#233; &#128512; ~\ud83d", HtmlTool.Tool.With("café 😀 ~\ud83d", ("letters", "Write")).Text);

    [Fact]
    public void Goes_the_way_it_is_told()
    {
        Assert.Equal("&amp;lt;", HtmlTool.Tool.With("&lt;", ("way", "Encode")).Text);
        Assert.Equal("a < b", HtmlTool.Tool.With("a < b", ("way", "Decode")).Text);
    }
}
