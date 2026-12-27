using Kitbelt.Tools.Xml;

namespace Kitbelt.Tools.Tests;

public sealed class XmlToolTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("kitbelt-xml-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Puts_every_element_on_a_line() => Assert.Equal(
        """
        <?xml version="1.0" encoding="utf-16"?>
        <!-- A shop -->
        <shop open='yes' xmlns:a="b">
          <item id="1">Milk &amp; caf&#233;</item>
          <item/>
          <empty></empty>
          <!-- end -->
        </shop>
        """.ReplaceLineEndings("\n"),
        XmlTool.Tool.With("""
          <?xml version="1.0" encoding="utf-16"?><!-- A shop --><shop   open = 'yes'
             xmlns:a="b" ><item id="1">Milk &amp; caf&#233;</item><item />

          <empty></empty><!-- end --></shop >
        """).Text);

    [Theory]
    [InlineData("<p>Hello <b>big</b> <i>world</i></p>")]
    [InlineData("<p><b>big</b> <i>world</i> Hello</p>")]
    [InlineData("<a><![CDATA[ <x> ]]></a>")]
    [InlineData("<a xml:space=\"preserve\"> <b/> </a>")]
    [InlineData("<a b=\"1 &gt; 2 > 1\"/>")]
    [InlineData("<a> </a>")]
    public void Moves_nothing_next_to_text(string xml) => Assert.Equal(xml, XmlTool.Tool.With(xml).Text);

    [Theory]
    [InlineData("4 spaces", "<a>\n    <b/>\n</a>")]
    [InlineData("Tabs", "<a>\n\t<b/>\n</a>")]
    [InlineData("One line", "<a><b/></a>")]
    public void Indents_as_chosen(string indent, string result) => Assert.Equal(result, XmlTool.Tool.With("<a>\r\n <b/></a>", ("indent", indent)).Text);

    [Fact]
    public void Keeps_a_doctype() => Assert.Equal(
        "<!DOCTYPE a [<!ENTITY x \"]>\">]>\n<a>&x;</a>",
        XmlTool.Tool.With("<!DOCTYPE a [<!ENTITY x \"]>\">]><a>&x;</a>").Text);

    [Theory]
    [InlineData("<a>\n  <b>\n</a>", "</a> doesn't fit <b>, which is still open.", 10)]
    [InlineData(" <a><b></b>", "<a> is never closed.", 1)]
    [InlineData("<a/><b/>", "Only one element can stand at the top, and this is a second one.", 4)]
    [InlineData("<a></a><b/>", "Only one element can stand at the top, and this is a second one.", 7)]
    [InlineData("<a>1 < 2</a>", "This < isn't the start of a tag, or the tag is never closed with a >. As a character it is written as &lt;.", 5)]
    public void Says_what_is_wrong(string xml, string problem, int position)
    {
        var ran = XmlTool.Tool.With(xml);

        Assert.Equal((problem, position), (ran.Problem?.Message, ran.Problem?.Position));
    }

    [Theory]
    [InlineData("<a b=1/>")]
    [InlineData("<a>&nope;</a>")]
    [InlineData("<a>Tom & Jerry</a>")]
    [InlineData("<a b=\"1\" b=\"2\"/>")]
    [InlineData("just text")]
    [InlineData("<a")]
    public void Never_leaves_a_mistake_without_words(string xml)
    {
        var problem = XmlTool.Tool.With(xml).Problem!;

        Assert.DoesNotContain("position", problem.Message);
        Assert.InRange(problem.Position, 0, xml.Length);
    }

    [Fact]
    public void Stops_entities_that_grow()
    {
        var lines = Enumerable.Range(1, 9).Select(i => $"<!ENTITY a{i} \"{string.Concat(Enumerable.Repeat($"&a{i - 1};", 10))}\">");

        Assert.NotNull(XmlTool.Tool.With($"<!DOCTYPE a [<!ENTITY a0 \"ha\">{string.Concat(lines)}]><a>&a9;</a>").Problem);
    }

    [Fact]
    public void Never_loads_a_file_from_an_entity()
    {
        var secret = Path.Combine(_folder.FullName, "secret.txt");
        File.WriteAllText(secret, "secret");

        var ran = XmlTool.Tool.With($"<!DOCTYPE a [<!ENTITY x SYSTEM \"{new Uri(secret)}\">]><a>&x;</a>");

        Assert.DoesNotContain("secret<", ran.Text);
    }

    [Fact]
    public void Checks_against_an_xsd()
    {
        var xsd = Path.Combine(_folder.FullName, "shop.xsd");
        File.WriteAllText(Path.Combine(_folder.FullName, "price.xsd"), """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:simpleType name="price"><xs:restriction base="xs:decimal"/></xs:simpleType></xs:schema>
            """);
        File.WriteAllText(xsd, """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:include schemaLocation="price.xsd"/><xs:element name="item" type="price"/></xs:schema>
            """);

        Assert.Equal("Fits the XSD", XmlTool.Tool.With("<item>1.5</item>", $"\"{xsd}\"").Note);

        var wrong = XmlTool.Tool.With("<item>\nfree</item>", xsd);
        Assert.Contains("'item'", wrong.Problem?.Message);
        Assert.False(wrong.Problem?.InField);

        Assert.NotNull(XmlTool.Tool.With("<other/>", xsd).Problem);
        Assert.True(XmlTool.Tool.With("<item>1</item>", xsd + "x").Problem?.InField);

        File.WriteAllText(xsd, "<xs:schema");
        Assert.True(XmlTool.Tool.With("<item>1</item>", xsd).Problem?.InField);
    }

    [Fact]
    public void Never_loads_an_xsd_from_the_internet()
    {
        var xsd = Path.Combine(_folder.FullName, "far.xsd");
        File.WriteAllText(xsd, """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:include schemaLocation="http://localhost:1/x.xsd"/><xs:element name="item" type="price"/></xs:schema>
            """);

        Assert.True(XmlTool.Tool.With("<item>1</item>", xsd).Problem?.InField);
    }

    [Fact]
    public void Can_take_many_levels_and_a_large_text()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var deep = string.Concat(Enumerable.Repeat("<a>", 5_000)) + string.Concat(Enumerable.Repeat("</a>", 5_000));

        Assert.Null(XmlTool.Tool.With(deep, ("indent", "One line")).Problem);
        Assert.Null(XmlTool.Tool.With($"<a>{string.Concat(Enumerable.Repeat("<b c=\"d\">text</b>", 100_000))}</a>").Problem);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"It took {clock.Elapsed}.");
    }
}
