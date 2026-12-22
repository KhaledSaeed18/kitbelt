using Kitbelt.Core;
using Kitbelt.Tools.ScreenText;

namespace Kitbelt.Tools.Tests;

public class ScreenTextToolTests
{
    [Fact]
    public void Lines_come_from_top_to_bottom() =>
        Assert.Equal("Hello world\nSecond line", Read(Line(100, (0, "Second"), (70, "line")), Line(50, (0, "Hello"), (60, "world"))));

    [Fact]
    public void A_table_that_comes_column_by_column_has_its_rows_again() =>
        Assert.Equal(
            "Name\tSize\nphoto.png\t2.4 MB",
            Read(Line(44, (0, "Name")), Line(94, (0, "photo.png")), Line(48, (300, "Size")), Line(100, (300, "2.4"), (340, "MB"))));

    [Fact]
    public void A_torn_row_with_a_small_gap_is_one_text() =>
        Assert.Equal("public static int", Read(Line(44, (0, "public")), Line(44, (75, "static"), (145, "int"))));

    [Fact]
    public void Chinese_has_no_spaces_but_words_next_to_it_do() =>
        Assert.Equal("你好 Kitbelt", Read(Line(0, (0, "你"), (12, "好"), (30, "Kitbelt"))));

    [Fact]
    public void One_paragraph_has_no_breaks_and_no_tabs() =>
        Assert.Equal("One two three", Read("One paragraph", Line(0, (0, "One"), (300, "two")), Line(50, (0, "three"))).Text);

    [Fact]
    public void Without_text_it_says_so_and_has_nothing_to_copy()
    {
        var result = Read("As on the screen", new ScreenLine([]));

        Assert.Equal("", result.Text);
        Assert.StartsWith("No text", result.Problem);
    }

    [Fact]
    public void Many_words_are_no_problem()
    {
        var lines = Enumerable.Range(0, 20_000).Select(row => Line(row * 40, (0, "a"), (30, "b"))).Reverse().ToArray();

        Assert.Equal(20_000, Read(lines).Split('\n').Length);
    }

    private static string Read(params ScreenLine[] lines) => Read("As on the screen", lines).Text;

    private static ScreenResult Read(string breaks, params ScreenLine[] lines) =>
        ScreenTextTool.Tool.ReadText!(lines, new Dictionary<string, string> { ["breaks"] = breaks });

    /// <summary>Every letter is 10 wide and 30 high.</summary>
    private static ScreenLine Line(int top, params (int Left, string Text)[] words) =>
        new([.. words.Select(word => new ScreenWord(word.Text, new(word.Left, top, word.Text.Length * 10, 30)))]);
}
