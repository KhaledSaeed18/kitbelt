using Kitbelt.Tools.Statistics;

namespace Kitbelt.Tools.Tests;

public class StatisticsToolTests
{
    [Fact]
    public void Counts_everything() => Assert.Equal(
        """
        Characters      49
        Without spaces  38
        Words           9
        Sentences       3
        Lines           4
        Paragraphs      2
        Longest line    27
        Bytes as UTF-8  57
        Length in code  54
        Time to read    less than a minute
        """.ReplaceLineEndings("\n"),
        StatisticsTool.Tool.With("Version 1.5 is out. Get it!\r\n\r\nCafés don't 😀\r\nclose\r\n").Text);

    [Theory]
    [InlineData("Words", "Don't use well-known names, me@example.com", "5")]
    [InlineData("Words", "a  b\tc\nd - e", "5")]
    [InlineData("Words", "...", "0")]
    [InlineData("Characters", "👨‍👩‍👧e\u0301", "2")]
    [InlineData("Characters", " ", "1")]
    [InlineData("Lines", "a\nb", "2")]
    [InlineData("Lines", "a\nb\n", "2")]
    [InlineData("Lines", "a\n\n", "2")]
    [InlineData("Paragraphs", "a\nb\n\n \n\nc\n", "2")]
    [InlineData("Paragraphs", "\n\n", "0")]
    [InlineData("Sentences", "One. Two? Three (3)! \"Four.\" Five", "5")]
    [InlineData("Sentences", "See kitbelt.exe or 1.5", "1")]
    [InlineData("Sentences", "A title\n\nand a text.", "2")]
    [InlineData("Bytes as UTF-8", "é€😀", "9")]
    public void Counts_as_people_do(string name, string text, string count) =>
        Assert.Equal(count, StatisticsTool.Tool.With(text).Text.Split('\n').First(line => line.StartsWith(name, StringComparison.Ordinal))[name.Length..].Trim());

    [Fact]
    public void Counts_the_bytes_of_a_file()
    {
        var text = StatisticsTool.Tool.Run(new("", "", new Dictionary<string, string>()) { Data = new MemoryStream([0xEF, 0xBB, 0xBF, (byte)'a', 13, 10]) }).Text;

        Assert.Contains("Bytes           6", text);
        Assert.Contains("Characters      2", text);
        Assert.NotNull(StatisticsTool.Tool.Run(new("", "", new Dictionary<string, string>()) { Data = new MemoryStream([0x89, 0x50, 0xFF]) }).Problem);
    }

    [Fact]
    public void Says_how_long_reading_takes() =>
        Assert.EndsWith("about 5 min", StatisticsTool.Tool.With(string.Concat(Enumerable.Repeat("word ", 1200))).Text);

    [Fact]
    public void Is_quick_with_a_large_text()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        foreach (var part in (string[])["word. ", "a", ".", "\n", " ", "a.", "😀"])
        {
            StatisticsTool.Tool.With(string.Concat(Enumerable.Repeat(part, 300_000)));
        }

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"It took {clock.Elapsed}.");
    }
}
