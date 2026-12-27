using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

/// <summary>What search suggests for a text that was pasted into it.</summary>
[Collection(Alone.Name)]
public class PasteTests
{
    private static readonly ToolSearch Search = new(ToolList.All);

    [Theory]
    [InlineData("{\"a\": 1}", "json, json-yaml")]
    [InlineData("\uFEFF[1, 2", "json, json-yaml")]
    [InlineData("[{\"a\": 1}]", "json, json-yaml, json-csv")]
    [InlineData("name,price,tax\nMilk,1.29,0.09", "json-csv")]
    [InlineData("name\tprice\nMilk\t1.29", "json-csv")]
    [InlineData("Dear all, hello, you\nToday, or later, we meet", "")]
    [InlineData("name: shop\nport: 3000", "json-yaml")]
    [InlineData("<?xml version=\"1.0\"?><a/>", "xml")]
    [InlineData("<a href=\"x\">1 &amp; 2</a>", "xml, html-encoding")]
    [InlineData("a < b and c > d", "")]
    [InlineData("SELECT a, b\nFROM t", "sql")]
    [InlineData("Select one of these", "")]
    [InlineData("Update the set of rules", "")]
    [InlineData("#0a7d5a", "color-formats")]
    [InlineData("rgb(10 125 90 / 50%)", "color-formats")]
    [InlineData("#1234", "color-formats")]
    [InlineData("#12", "")]
    [InlineData("0xFF", "number-bases")]
    [InlineData("0 9 * * 1-5", "cron")]
    [InlineData("*/5 * * * *", "cron")]
    [InlineData("1 2 3 4 5", "")]
    [InlineData("https://a.example/?q=1&b=2", "url-parts")]
    [InlineData("https://a.example/?q=a%20b", "url-encoding, url-parts")]
    [InlineData("https://a.example/page", "")]
    [InlineData("-----BEGIN CERTIFICATE-----\nMIIB", "certificates")]
    [InlineData("\"one\\ntwo\"", "escaped-characters")]
    [InlineData("{\\\"a\\\": 1}", "json, json-yaml, escaped-characters")]
    [InlineData("---\r\na: 1", "json-yaml")]
    [InlineData("1766188800", "dates")]
    [InlineData("1766188800123", "dates")]
    [InlineData("Sun, 20 Dec 2026 09:30:00 GMT", "dates")]
    [InlineData("2026-12-20\n2026-12-21", "dates")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.abc", "jwt")]
    [InlineData("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.e30.abc", "jwt")]
    [InlineData("SGVsbG8sIHdvcmxkIQ==", "base64-text")]
    [InlineData("data:text/plain;base64,SGVsbG8=", "base64-text")]
    [InlineData("caf%C3%A9%20au%20lait", "url-encoding")]
    [InlineData("0190f3a2-7c1e-7b3d-9a4f-1c2d3e4f5a6b", "uuid")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV", "uuid")]
    [InlineData("\"C:\\Users\\me\\setup file.exe\"", "hashes")]
    [InlineData("\\\\server\\share\\setup.exe", "hashes")]
    [InlineData(@"^\d{3}-\d+$", "regex")]
    [InlineData(@"  \w+@\w+  ", "regex")]
    [InlineData("/error|warning/i", "regex")]
    [InlineData("/error/gi", "regex")]
    [InlineData("s/old/new/", "regex")]
    [InlineData("(?P<year>[0-9]{4})", "regex")]
    [InlineData("(?i)hello", "regex")]
    [InlineData("/usr/bin", "")]
    [InlineData("/usr/", "")]
    [InlineData("/users/{id}/", "")]
    [InlineData("/v1.0/", "")]
    [InlineData("What is this (really)?", "")]
    [InlineData("**bold** and *more*", "")]
    [InlineData("costs $5 or $6", "")]
    [InlineData("*.cs", "")]
    [InlineData("{\"pattern\": \"\\\\d+\"}", "json, json-yaml")]
    [InlineData("D:\\data\\work\\s+x.txt", "hashes")]
    [InlineData("Just a sentence, 100% plain.", "")]
    [InlineData("localhost:3000", "")]
    [InlineData("a\ud83d", "")]
    [InlineData("  \n ", "")]
    public void Suggests_the_tools_that_fit(string text, string expected) =>
        Assert.Equal(expected, string.Join(", ", Search.FindFor(text).Select(tool => tool.Id)));

    /// <summary>Otherwise a tool could stand in the way of the one that was searched for.</summary>
    [Fact]
    public void Never_takes_a_search_for_something_pasted() =>
        Assert.All(
            ToolList.All.SelectMany(tool => tool.OtherWords.Prepend(tool.Name)),
            words => Assert.True(Search.FindFor(words).Count == 0, $"\"{words}\" looks pasted."));

    [Fact]
    public void Is_quick_with_a_huge_text()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        foreach (var part in (string[])["a", " ", "a: ", "%20", "[", "eyJ", "2026 ", "\n", "\\", "[a]+", "(", "/"])
        {
            Search.FindFor(string.Concat(Enumerable.Repeat(part, 300_000)));
        }

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"It took {clock.Elapsed}.");
    }
}
