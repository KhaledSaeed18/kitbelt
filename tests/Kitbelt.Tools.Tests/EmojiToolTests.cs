using Kitbelt.Core;
using Kitbelt.Tools.Emoji;

namespace Kitbelt.Tools.Tests;

public class EmojiToolTests
{
    [Theory]
    [InlineData("rocket", "U+1F680")]
    [InlineData("deploy", "U+1F680")]
    [InlineData("thumbs up", "U+1F44D")]
    [InlineData("right arrow", "U+2192")]
    [InlineData("right arrow", "U+27A1")]
    [InlineData("euro sign", "U+20AC")]
    [InlineData("greek small letter alpha", "U+03B1")]
    [InlineData("U+2713", "U+2713")]
    [InlineData("🚀", "U+1F680")]
    [InlineData("→", "U+2192")]
    public void Finds_by_name(string typed, string code) => Assert.Contains(EmojiTool.List(typed).Sections, section => section.Rows[0].Value == code);

    [Fact]
    public void Shows_the_usual_ones_first()
    {
        var section = Assert.Single(EmojiTool.List(" ").Sections);

        Assert.Equal(36, section.Rows.Count);
    }

    [Fact]
    public void Copies_in_three_ways()
    {
        var row = EmojiTool.List("rocket").Sections[0].Rows[0];

        Assert.Equal("🚀", Assert.IsType<CopyAction>(row.Main).Text);
        Assert.Equal(["&#x1F680;", "\\u{1F680}", "U+1F680"], row.More.Cast<CopyAction>().Select(copy => copy.Text));
    }

    [Fact]
    public void Asks_for_the_colored_form_where_it_is_needed() =>
        Assert.Equal("\u2764\uFE0F", Assert.IsType<CopyAction>(EmojiTool.List("heavy black heart").Sections[0].Rows[0].Main).Text);

    [Fact]
    public void Shows_no_more_than_a_page_can_hold()
    {
        var answer = EmojiTool.List("a");

        Assert.All(answer.Sections, section => Assert.InRange(section.Rows.Count, 1, 100));
        Assert.Contains(answer.Sections, section => section.Note?.StartsWith("The first 100 of", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Says_when_there_is_none()
    {
        var answer = EmojiTool.List("qqqq");

        Assert.Empty(answer.Sections);
        Assert.Equal("Nothing found for \"qqqq\". The names are in English.", answer.Nothing);
    }
}
