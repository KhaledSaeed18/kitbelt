using System.Diagnostics;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Tests;

[Collection(Alone.Name)]
public class JsonPathTests
{
    private const string Shop = """
        {
          "shop": {
            "books": [
              { "title": "A", "price": 8, "tags": ["new", "red"] },
              { "title": "B", "price": 12.5 },
              { "title": "Café", "price": 8.0, "isbn": "0-553" }
            ],
            "my name": { "open": "yes" }
          },
          "limit": 10
        }
        """;

    [Theory]
    [InlineData("1e-30", "2e-30")]
    [InlineData("0", "1e-30")]
    [InlineData("-1e-30", "0")]
    [InlineData("-2", "-1")]
    [InlineData("9.99", "10")]
    [InlineData("0.12345678901234567890123456789012", "0.12345678901234567890123456789013")]
    [InlineData("1e999999999998", "1e999999999999")]
    public void Compares_numbers_without_rounding(string small, string large)
    {
        var (one, other) = (JsonSource.Read(small).Root, JsonSource.Read(large).Root);

        Assert.True(JsonItem.CompareNumbers(one, other) < 0);
        Assert.True(JsonItem.CompareNumbers(other, one) > 0);
    }

    [Theory]
    [InlineData("""{"a": 1, "b": [2]}""", """{"b": [2.0], "a": 1}""", true)]
    [InlineData("""{"a": 1}""", """{"a": 1, "b": 2}""", false)]
    [InlineData("""{"a": 1}""", """{"b": 1}""", false)]
    [InlineData("""{"a": 1, "a": 2}""", """{"a": 1, "a": 2}""", true)]
    [InlineData("""{"a": 1, "a": 2}""", """{"a": 2}""", true)]
    [InlineData("[1, 2]", "[1]", false)]
    public void Compares_objects_by_what_is_in_them(string one, string other, bool isSame) =>
        Assert.Equal(isSame, JsonSource.Read(one).Root.SameAs(JsonSource.Read(other).Root));

    [Fact]
    public void Compares_large_objects_at_once()
    {
        var item = JsonSource.Read($"{{{string.Join(',', Enumerable.Range(0, 50_000).Select(number => $"\"k{number}\": {number}"))}}}").Root;
        var clock = Stopwatch.StartNew();

        Assert.True(item.SameAs(item));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"It took {clock.Elapsed}.");
    }

    [Fact]
    public void Stops_when_a_path_finds_far_too_much()
    {
        var root = JsonSource.Read(string.Concat(Enumerable.Repeat("[1,", 400)) + "1" + new string(']', 400)).Root;

        Assert.Throws<JsonPathMistake>(() => JsonPath.Parse("$..*..*..*..*").Select(root));
    }

    [Theory]
    [InlineData("$[?$..a]")]
    [InlineData("$[?$..b]")]
    [InlineData("$[?count($..[?@.a > 1]) > 1]")]
    [InlineData("$[?match(@.text, '(a+)+')]")]
    public void Stops_a_filter_that_takes_too_long(string path)
    {
        var item = $$"""{"a": 1, "text": "{{new string('a', 40)}}!"}""";
        var root = JsonSource.Read($"[{string.Join(',', Enumerable.Repeat(item, 30_000))}]").Root;
        var search = new JsonPathSearch(root, TimeSpan.FromSeconds(0.3));
        var clock = Stopwatch.StartNew();

        Assert.Contains("takes too long", Assert.Throws<JsonPathMistake>(() => JsonPath.Parse(path).Select(root, search)).Message);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0.2, 3);
    }

    [Theory]
    [InlineData("length(", ")")]
    [InlineData("count($[?", "])")]
    [InlineData("(", ")")]
    [InlineData("!(", ")")]
    [InlineData("$[?", "]")]
    public void Refuses_a_filter_with_thousands_of_levels(string open, string close)
    {
        var path = $"$[?{string.Concat(Enumerable.Repeat(open, 20_000))}@{string.Concat(Enumerable.Repeat(close, 20_000))}==1]";

        Assert.Equal("This filter has too many levels.", Assert.Throws<JsonPathMistake>(() => JsonPath.Parse(path)).Message);
    }

    [Theory]
    [InlineData("100", "1e2")]
    [InlineData("0.010", "1E-2")]
    [InlineData("-0", "0.0")]
    public void Sees_the_same_number_in_other_words(string one, string other) =>
        Assert.Equal(0, JsonItem.CompareNumbers(JsonSource.Read(one).Root, JsonSource.Read(other).Root));

    [Theory]
    [InlineData("$.shop.books[0].title", "A")]
    [InlineData("shop.books[-1].title", "Café")]
    [InlineData("$.shop['my name'].open", "yes")]
    [InlineData("$..title", "A, B, Café")]
    [InlineData("$.shop.books[1:].title", "B, Café")]
    [InlineData("$.shop.books[::-1].title", "Café, B, A")]
    [InlineData("$.shop.books[0, 2].title", "A, Café")]
    [InlineData("$.shop.books[0]['title', 'price']", "A, 8")]
    [InlineData("$.shop.books[?@.price < $.limit].title", "A, Café")]
    [InlineData("$.shop.books[?@.price == 8].title", "A, Café")]
    [InlineData("$.shop.books[?@.isbn].title", "Café")]
    [InlineData("$.shop.books[?!@.isbn && (@.price > 10 || @.title == 'A')].title", "A, B")]
    [InlineData("$.shop.books[?length(@.title) == 4].title", "Café")]
    [InlineData("$.shop.books[?count(@.tags[*]) == 2].title", "A")]
    [InlineData("$.shop.books[?value(@..tags[0]) == 'new'].title", "A")]
    [InlineData("$.shop.books[?match(@.title, 'Caf.')].title", "Café")]
    [InlineData("$.shop.books[?match(@.title, 'Ca')].title", "")]
    [InlineData("$.shop.books[?search(@.title, 'Ca')].title", "Café")]
    [InlineData("$.nothing.here", "")]
    public void Finds_values(string path, string expected)
    {
        var found = JsonPath.Parse(path).Select(JsonSource.Read(Shop).Root);

        Assert.Equal(expected, string.Join(", ", found.Select(item => item.Text)));
    }

    // The position of the mistake is marked with a ^ in front of it.
    [Theory]
    [InlineData("$.^")]
    [InlineData("$.a[^")]
    [InlineData("$.a[0^")]
    [InlineData("$.a[^abc]")]
    [InlineData("$.a[^01]")]
    [InlineData("$[^'a")]
    [InlineData("$.a^ b")]
    [InlineData("$[?^]")]
    [InlineData("$[?@.a == ^]")]
    [InlineData("$[?^10]")]
    [InlineData("$[?^@.* == 1]")]
    [InlineData("$[?^size(@)]")]
    [InlineData("a[?^size(@)]")]
    public void Says_where_a_path_is_wrong(string marked)
    {
        var position = marked.IndexOf('^');

        var mistake = Assert.Throws<JsonPathMistake>(() => JsonPath.Parse(marked.Remove(position, 1)));

        Assert.Equal(position, mistake.Position);
    }
}
