using Kitbelt.Tools.Code;

namespace Kitbelt.Tools.Tests;

public class JsonToCodeToolTests
{
    private const string Order = """
        {"id": 12, "total": 9.5, "big": 12345678901, "paid": true, "note": null, "created-at": "2026-12-27T10:00:00Z",
         "items": [{"name": "Tea", "count": 1}, {"name": "Cup", "count": 2, "gift": true}], "tags": ["a"], "none": []}
        """;

    [Fact]
    public void Writes_typescript() => Assert.Equal(
        """
        export interface Order {
          id: number;
          total: number;
          big: number;
          paid: boolean;
          note: unknown;
          "created-at": string;
          items: Item[];
          tags: string[];
          none: unknown[];
        }

        export interface Item {
          name: string;
          count: number;
          gift?: boolean;
        }
        """.ReplaceLineEndings("\n"),
        Code("TypeScript"));

    [Fact]
    public void Writes_csharp()
    {
        var code = Code("C#");

        Assert.Contains("public sealed record Order(", code);
        Assert.Contains("[property: JsonPropertyName(\"id\")] int Id", code);
        Assert.Contains("long Big", code);
        Assert.Contains("[property: JsonPropertyName(\"created-at\")] DateTimeOffset CreatedAt", code);
        Assert.Contains("IReadOnlyList<Item> Items", code);
        Assert.Contains("bool? Gift", code);
    }

    [Fact]
    public void Writes_dart()
    {
        var code = Code("Dart");

        Assert.Contains("class Order {", code);
        Assert.Contains("final List<Item> items;", code);
        Assert.Contains("final bool? gift;", code);
        Assert.Contains("factory Order.fromJson(Map<String, dynamic> json)", code);
        Assert.Contains("Map<String, dynamic> toJson()", code);
    }

    [Theory]
    [InlineData("""[{"a": 1}, {"a": null}]""", "a: number | null;")]
    [InlineData("""{"a": [1, 2.5]}""", "a: number[];")]
    [InlineData("""{"a": {"b": {}}}""", "b: ")]
    public void Joins_what_is_in_a_list(string json, string part) =>
        Assert.Contains(part, JsonToCodeTool.Tool.With(json, "", ("language", "TypeScript")).Text);

    [Theory]
    [InlineData("[1, 2]", "", "There is no object in this JSON, so it needs no type.")]
    [InlineData("{\"a\": 1}", "two words", "A type is one word of letters and digits, such as Order.")]
    public void Says_what_is_wrong(string json, string name, string message) =>
        Assert.Equal(message, JsonToCodeTool.Tool.With(json, name, ("language", "TypeScript")).Problem?.Message);

    [Fact]
    public void Says_where_the_json_is_wrong() => Assert.Equal(8, JsonToCodeTool.Tool.With("{\"a\": 1 \"b\": 2}").Problem?.Position);

    private static string Code(string language)
    {
        var result = JsonToCodeTool.Tool.With(Order, "Order", ("language", language));

        Assert.Null(result.Problem);
        return result.Text;
    }
}
