namespace Kitbelt.Core.Tests;

public class TextStartTests
{
    [Theory]
    [InlineData("")]
    [InlineData("one\ntwo\n")]
    public void Shows_all_of_a_normal_text(string text) =>
        Assert.Equal(new TextStart(text, IsCut: false, HasLongLines: false), TextStart.Of(text));

    [Fact]
    public void Shows_the_start_of_a_text_with_very_many_lines()
    {
        var text = string.Concat(Enumerable.Repeat("a line\n", 100_000));

        var start = TextStart.Of(text);

        Assert.True(start.IsCut);
        Assert.False(start.HasLongLines);
        Assert.Equal(200_000, start.Text.Length);
        Assert.StartsWith(start.Text, text);
    }

    [Theory]
    [InlineData(1_000, false, false)]
    [InlineData(10_000, true, false)]
    [InlineData(50_000, true, true)]
    public void Shows_less_when_a_line_is_very_long(int length, bool isLong, bool isCut)
    {
        var start = TextStart.Of("first\n" + new string('a', length));

        Assert.Equal(isLong, start.HasLongLines);
        Assert.Equal(isCut, start.IsCut);
    }

    [Fact]
    public void Never_cuts_an_emoji_in_half()
    {
        var start = TextStart.Of("a" + string.Concat(Enumerable.Repeat("\U0001F600", 40_000)));

        Assert.True(start.IsCut);
        Assert.False(char.IsHighSurrogate(start.Text[^1]));
    }
}
