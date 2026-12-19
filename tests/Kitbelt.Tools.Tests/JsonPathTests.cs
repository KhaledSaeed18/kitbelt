using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Tests;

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
