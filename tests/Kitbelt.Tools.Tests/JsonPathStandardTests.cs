using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Tests;

/// <summary>Examples from the JSONPath standard, RFC 9535.</summary>
public class JsonPathStandardTests
{
    private const string Filters = """
        {
          "a": [3, 5, 1, 2, 4, 6, {"b": "j"}, {"b": "k"}, {"b": {}}, {"b": "kilo"}],
          "o": {"p": 1, "q": 2, "r": 3, "s": 5, "t": {"u": 6}},
          "e": "f"
        }
        """;

    private const string Inside = """{"o": {"j": 1, "k": 2}, "a": [5, 3, [{"j": 4}, {"k": 6}]]}""";

    private const string Nulls = """{"a": null, "b": [null], "c": [{}], "null": 1}""";

    private const string Slices = """["a", "b", "c", "d", "e", "f", "g"]""";

    [Theory]
    [InlineData(Filters, "$.a[?@.b == 'kilo']", """{"b":"kilo"}""")]
    [InlineData(Filters, "$.a[?(@.b == 'kilo')]", """{"b":"kilo"}""")]
    [InlineData(Filters, "$.a[?@>3.5]", "5 4 6")]
    [InlineData(Filters, "$.a[?@.b]", """{"b":"j"} {"b":"k"} {"b":{}} {"b":"kilo"}""")]
    [InlineData(Filters, "$.o[?@<3, ?@<3]", "1 2 1 2")]
    [InlineData(Filters, "$.a[?@<2 || @.b == \"k\"]", """1 {"b":"k"}""")]
    [InlineData(Filters, "$.a[?match(@.b, \"[jk]\")]", """{"b":"j"} {"b":"k"}""")]
    [InlineData(Filters, "$.a[?search(@.b, \"[jk]\")]", """{"b":"j"} {"b":"k"} {"b":"kilo"}""")]
    [InlineData(Filters, "$.o[?@>1 && @<4]", "2 3")]
    [InlineData(Filters, "$.o[?@.u || @.x]", """{"u":6}""")]
    [InlineData(Filters, "$.a[?@.b == $.x]", "3 5 1 2 4 6")]
    [InlineData(Inside, "$..j", "1 4")]
    [InlineData(Inside, "$..[0]", """5 {"j":4}""")]
    [InlineData(Inside, "$.o..[*, *]", "1 2 1 2")]
    [InlineData(Inside, "$.a..[0, 1]", """5 3 {"j":4} {"k":6}""")]
    [InlineData(Nulls, "$.a", "null")]
    [InlineData(Nulls, "$.a[0]", "")]
    [InlineData(Nulls, "$.a.d", "")]
    [InlineData(Nulls, "$.b[?@]", "null")]
    [InlineData(Nulls, "$.b[?@==null]", "null")]
    [InlineData(Nulls, "$.c[?@.d==null]", "")]
    [InlineData(Nulls, "$.null", "1")]
    [InlineData(Slices, "$[1:3]", "\"b\" \"c\"")]
    [InlineData(Slices, "$[5:]", "\"f\" \"g\"")]
    [InlineData(Slices, "$[1:5:2]", "\"b\" \"d\"")]
    [InlineData(Slices, "$[5:1:-2]", "\"f\" \"d\"")]
    [InlineData(Slices, "$[1:5:0]", "")]
    public void Finds_what_the_standard_says(string json, string path, string expected)
    {
        var writer = new JsonWriter(indent: null, sort: false);
        var found = JsonPath.Parse(path).Select(JsonSource.Read(json).Root);

        Assert.Equal(expected, string.Join(' ', found.Select(writer.Write)));
    }

    [Theory]
    [InlineData("$.absent1 == $.absent2", true)]
    [InlineData("$.absent1 <= $.absent2", true)]
    [InlineData("$.absent == 'g'", false)]
    [InlineData("$.absent1 != $.absent2", false)]
    [InlineData("$.absent != 'g'", true)]
    [InlineData("1 <= 2", true)]
    [InlineData("1 > 2", false)]
    [InlineData("13 == '13'", false)]
    [InlineData("'a' <= 'b'", true)]
    [InlineData("'a' > 'b'", false)]
    [InlineData("$.obj == $.arr", false)]
    [InlineData("$.obj != $.arr", true)]
    [InlineData("$.obj == $.obj", true)]
    [InlineData("$.arr == $.arr", true)]
    [InlineData("1 <= $.arr", false)]
    [InlineData("1 >= $.arr", false)]
    [InlineData("true <= true", true)]
    [InlineData("true > true", false)]
    public void Compares_as_the_standard_says(string comparison, bool expected)
    {
        var root = JsonSource.Read("""{"obj": {"x": "y"}, "arr": [2, 3]}""").Root;

        Assert.Equal(expected ? 2 : 0, JsonPath.Parse($"$[?{comparison}]").Select(root).Count);
    }
}
