using Kitbelt.Core;
using Kitbelt.Tools.Markdown;

namespace Kitbelt.Tools.Tests;

public class MarkdownToolTests
{
    [Theory]
    [InlineData("# One\n\n## Two ##\n\n### Three #x", "<h1>One</h1>\n<h2>Two</h2>\n<h3>Three #x</h3>")]
    [InlineData("#hashtag\n\n####### seven", "<p>#hashtag</p>\n<p>####### seven</p>")]
    [InlineData("One\ntwo\n===\n\nThree\n---", "<h1>One\ntwo</h1>\n<h2>Three</h2>")]
    [InlineData("a\n***\n- - -\n__", "<p>a</p>\n<hr />\n<hr />\n<p>__</p>")]
    [InlineData("one\n  two\n    three", "<p>one\ntwo\nthree</p>")]
    [InlineData("    code\n\n      more\n\ntext", "<pre><code>code\n\n  more\n</code></pre>\n<p>text</p>")]
    [InlineData("```js title\na < b\n\n```\ntext", "<pre><code class=\"language-js\">a &lt; b\n\n</code></pre>\n<p>text</p>")]
    [InlineData("~~~\n```\n~~~", "<pre><code>```\n</code></pre>")]
    [InlineData("```\nnever closed", "<pre><code>never closed\n</code></pre>")]
    [InlineData("> a\nb\n> > c", "<blockquote>\n<p>a\nb</p>\n<blockquote>\n<p>c</p>\n</blockquote>\n</blockquote>")]
    [InlineData("> a\n\nb", "<blockquote>\n<p>a</p>\n</blockquote>\n<p>b</p>")]
    [InlineData("> ```\n> x\ny", "<blockquote>\n<pre><code>x\n</code></pre>\n</blockquote>\n<p>y</p>")]
    public void Reads_blocks(string text, string html) => Assert.Equal(html, Html(text));

    [Theory]
    [InlineData("- a\n- b\n  - c\n- d", "<ul>\n<li>a</li>\n<li>b\n<ul>\n<li>c</li>\n</ul>\n</li>\n<li>d</li>\n</ul>")]
    [InlineData("- a\n\n- b", "<ul>\n<li>\n<p>a</p>\n</li>\n<li>\n<p>b</p>\n</li>\n</ul>")]
    [InlineData("3. a\n4. b", "<ol start=\"3\">\n<li>a</li>\n<li>b</li>\n</ol>")]
    [InlineData("1) a\n1. b", "<ol>\n<li>a</li>\n</ol>\n<ol>\n<li>b</li>\n</ol>")]
    [InlineData("- a\n+ b", "<ul>\n<li>a</li>\n</ul>\n<ul>\n<li>b</li>\n</ul>")]
    [InlineData("- a\nlazy", "<ul>\n<li>a\nlazy</li>\n</ul>")]
    [InlineData("- a\n\n  b\n\nc", "<ul>\n<li>\n<p>a</p>\n<p>b</p>\n</li>\n</ul>\n<p>c</p>")]
    [InlineData("1. a\n\n   ```\n   x\n\n   y\n   ```", "<ol>\n<li>\n<p>a</p>\n<pre><code>x\n\ny\n</code></pre>\n</li>\n</ol>")]
    [InlineData("It was\n1986. A year", "<p>It was\n1986. A year</p>")]
    [InlineData("text\n- a", "<p>text</p>\n<ul>\n<li>a</li>\n</ul>")]
    [InlineData("- [ ] open\n- [x] done", "<ul>\n<li><input type=\"checkbox\" disabled /> open</li>\n<li><input type=\"checkbox\" checked disabled /> done</li>\n</ul>")]
    [InlineData("-\n- b", "<ul>\n<li></li>\n<li>b</li>\n</ul>")]
    [InlineData("-one\n\n2.two", "<p>-one</p>\n<p>2.two</p>")]
    [InlineData("- # a\n- > b", "<ul>\n<li>\n<h1>a</h1>\n</li>\n<li>\n<blockquote>\n<p>b</p>\n</blockquote>\n</li>\n</ul>")]
    [InlineData("-\ta\n\n\tb", "<ul>\n<li>\n<p>a</p>\n<p>b</p>\n</li>\n</ul>")]
    public void Reads_lists(string text, string html) => Assert.Equal(html, Html(text));

    [Theory]
    [InlineData("*a* _b_ **c** __d__ ***e***", "<em>a</em> <em>b</em> <strong>c</strong> <strong>d</strong> <em><strong>e</strong></em>")]
    [InlineData("a * b * c, 2*3*4, snake_case_name", "a * b * c, 2<em>3</em>4, snake_case_name")]
    [InlineData("**a *b* c**", "<strong>a <em>b</em> c</strong>")]
    [InlineData("*a **b***", "<em>a <strong>b</strong></em>")]
    [InlineData("**a* b", "*<em>a</em> b")]
    [InlineData("*foo**bar**baz*", "<em>foo<strong>bar</strong>baz</em>")]
    [InlineData("*foo**bar*", "<em>foo**bar</em>")]
    [InlineData("~~a~~ ~b~ ~~~c~~~", "<del>a</del> <del>b</del> ~~~c~~~")]
    [InlineData("`a*b*` ``x ` y`` ` `` ` `open", "<code>a*b*</code> <code>x ` y</code> <code>``</code> `open")]
    [InlineData(@"\*a\* \a &amp; &copy; &nope;", @"*a* \a &amp; © &amp;nope;")]
    [InlineData("a  \nb\\\nc\nd", "a<br />\nb<br />\nc\nd")]
    [InlineData("1 < 2 <b>x</b><!-- y -->", "1 &lt; 2 <b>x</b><!-- y -->")]
    public void Reads_what_is_in_a_line(string text, string html) => Assert.Equal($"<p>{html}</p>", Html(text));

    [Theory]
    [InlineData("[a](https://x.org \"T\")", "<a href=\"https://x.org\" title=\"T\">a</a>")]
    [InlineData("[a *b*](<x y> 'T') [](z)", "<a href=\"x%20y\" title=\"T\">a <em>b</em></a> <a href=\"z\"></a>")]
    [InlineData("[wiki](https://x.org/A_(b))", "<a href=\"https://x.org/A_(b)\">wiki</a>")]
    [InlineData("![a *b*](c.png)", "<img src=\"c.png\" alt=\"a b\" />")]
    [InlineData("[![a](b.png)](c)", "<a href=\"c\"><img src=\"b.png\" alt=\"a\" /></a>")]
    [InlineData("[a [b](c) d](e)", "[a <a href=\"c\">b</a> d](e)")]
    [InlineData("[a] (b) [c", "[a] (b) [c")]
    [InlineData("*a [b*](c)", "*a <a href=\"c\">b*</a>")]
    [InlineData("<https://x.org/?a=b&c> <me@x.org>", "<a href=\"https://x.org/?a=b&amp;c\">https://x.org/?a=b&amp;c</a> <a href=\"mailto:me@x.org\">me@x.org</a>")]
    [InlineData("See https://x.org/a_b_c. (www.x.org)", "See <a href=\"https://x.org/a_b_c\">https://x.org/a_b_c</a>. (<a href=\"http://www.x.org\">www.x.org</a>)")]
    public void Reads_links(string text, string html) => Assert.Equal($"<p>{html}</p>", Html(text));

    [Fact]
    public void Finds_addresses_that_come_later()
    {
        Assert.Equal(
            "<p><a href=\"/u\" title=\"T\">Foo  Bar</a>, <a href=\"/u\" title=\"T\">x</a>, <a href=\"/v\">b</a> and [c]</p>",
            Html("[Foo  Bar], [x][foo bar], [b][] and [c]\n\n[foo bar]: /u\n  \"T\"\n[b]: </v>\n[b]: /second"));
    }

    [Fact]
    public void Reads_tables()
    {
        Assert.Equal(
            "<table>\n<thead>\n<tr>\n<th style=\"text-align: left\">a</th>\n<th style=\"text-align: right\"><em>b</em></th>\n</tr>\n</thead>\n"
            + "<tbody>\n<tr>\n<td style=\"text-align: left\">1|2</td>\n<td style=\"text-align: right\"></td>\n</tr>\n</tbody>\n</table>\n<p>end</p>",
            Html("| a | *b* |\n|:--|--:|\n| 1\\|2 |\n\nend"));
        Assert.Equal("<p>a | b\n--- | --- | ---</p>", Html("a | b\n--- | --- | ---"));
        Assert.Equal("<h2>a</h2>", Html("a\n---"));
    }

    [Fact]
    public void Leaves_html_as_it_is()
    {
        Assert.Equal("<p align=\"center\">\n  *x*\n</p>\n<p><em>y</em></p>", Html("<p align=\"center\">\n  *x*\n</p>\n\n*y*"));
        Assert.Equal("<!-- a\n\nb -->\n<p>c</p>", Html("<!-- a\n\nb -->\nc"));
        Assert.Equal("<script>\n\n*x*\n</script>\n<p>c</p>", Html("<script>\n\n*x*\n</script>\nc"));
    }

    [Fact]
    public void Leaves_out_the_settings_at_the_start()
    {
        Assert.Equal("<h1>a</h1>", Html("---\ntitle: x\ntags:\n  - y\n---\n# a"));
        Assert.Equal("<hr />\n<p>just text</p>\n<hr />", Html("---\njust text\n\n---"));
    }

    [Fact]
    public void Shows_the_page_or_the_html()
    {
        Assert.IsType<RichHeading>(MarkdownTool.Tool.With("# a").Page![0]);
        Assert.Null(MarkdownTool.Tool.With("# a", ("show", "The HTML")).Page);
        Assert.Equal(TextResult.Empty, MarkdownTool.Tool.With(" \n"));
    }

    /// <summary>The page in the app keeps every part that is the same as before.</summary>
    [Fact]
    public void Knows_which_parts_are_the_same()
    {
        const string text = "# a *b*\n\n- [x] c `d`\n\n| e |\n|--:|\n| [f](g) |\n\n> h\n\n";
        var first = MarkdownTool.Tool.With(text + "i").Page!;
        var second = MarkdownTool.Tool.With(text + "j").Page!;

        Assert.Equal([true, true, true, true, false], first.Zip(second, (one, other) => one.Equals(other)));
    }

    /// <summary>What is made to be slow or to go too deep, and has ended other readers.</summary>
    [Theory]
    [InlineData("*a **a ", "")]
    [InlineData("*a", "")]
    [InlineData("a**b", "")]
    [InlineData("a_ ", "")]
    [InlineData("_a __", "")]
    [InlineData("[", "")]
    [InlineData("[a](", "")]
    [InlineData("![[]()", "")]
    [InlineData("]", "")]
    [InlineData("`a``", "")]
    [InlineData("[`", "")]
    [InlineData("<!--", "")]
    [InlineData("<a ", "")]
    [InlineData("<a b=\"", "")]
    [InlineData("> ", "x")]
    [InlineData("- ", "x")]
    [InlineData("1. ", "x")]
    [InlineData("&", "")]
    [InlineData("a|", "\n-|-")]
    [InlineData("[a]: b\n", "")]
    [InlineData("- a\n\n", "")]
    [InlineData("> a\n- b\n", "")]
    [InlineData("```\n", "")]
    [InlineData("- ```\n", "")]
    [InlineData("a\n", "===")]
    [InlineData("[a\n", "")]
    [InlineData("\\", "")]
    [InlineData("www.", "")]
    [InlineData("http://a)", "")]
    public async Task Is_quick_with_what_is_made_to_be_slow(string part, string end)
    {
        var text = string.Concat(Enumerable.Repeat(part, 20_000)) + end;
        await Task.Run(() => MarkdownTool.Tool.With(text)).WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Is_quick_with_links_in_links()
    {
        var text = string.Concat(Enumerable.Repeat("[a ", 200)) + string.Concat(Enumerable.Repeat("](b)", 200));
        await Task.Run(() => MarkdownTool.Tool.With(text)).WaitAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>Whatever is typed, there is always a page, and never an error.</summary>
    [Fact]
    public void Reads_any_mix_of_signs()
    {
        var random = new Random(7);
        string[] parts = ["*", "**", "_", "`", "```", "~~", "[", "]", "(", ")", "!", "<", ">", "&", "\\", "\n", "\n\n", " ", "    ", "\t", "- ", "1. ", "# ", "|", "---", ":", "=", "a", "b", "<b>", "x.org", "\"", "[ ] "];

        for (var round = 0; round < 20_000; round++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 25)).Select(_ => parts[random.Next(parts.Length)]));
            var problem = Record.Exception(() => Html(text));
            Assert.True(problem is null, $"{text}\n{problem}");
        }
    }

    private static string Html(string text) => MarkdownTool.Tool.With(text).Text;
}
