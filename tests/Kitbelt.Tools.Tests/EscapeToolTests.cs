using Kitbelt.Tools.Escapes;

namespace Kitbelt.Tools.Tests;

public class EscapeToolTests
{
    [Theory]
    [InlineData("say \"hi\"\n\tit's \u0001", @"say \""hi\""\n\tit's \u0001")]
    [InlineData(@"C:\new\table", @"C:\\new\\table")]
    [InlineData(@"\\server\new", @"\\\\server\\new")]
    [InlineData(@"\d+ items", @"\\d+ items")]
    [InlineData("a\r\nb", @"a\r\nb")]
    public void Adds_backslashes(string text, string escaped)
    {
        var ran = EscapeTool.Tool.With(text);

        Assert.Equal((escaped, "Backslashes added"), (ran.Text, ran.Note));
        Assert.Equal(text, EscapeTool.Tool.With(escaped, ("way", "Remove")).Text);
    }

    [Theory]
    [InlineData(@"""{\""a\"": \""b\""}""", "{\"a\": \"b\"}")]
    [InlineData(@"{\""a\"": 1}", "{\"a\": 1}")]
    [InlineData(@"caf\u00e9 \u{1F600} \U0001F600 \ud83d\ude00 \x41", "café 😀 😀 😀 A")]
    [InlineData("one \\\ntwo\\\r\n", "one two")]
    [InlineData(@"\\ \/ \' \` \$ \e[0m", "\\ / ' ` $ \u001b[0m")]
    [InlineData(@"C:\\new\\table", @"C:\new\table")]
    public void Removes_backslashes(string escaped, string text)
    {
        var ran = EscapeTool.Tool.With(escaped);

        Assert.Equal((text, "Backslashes removed"), (ran.Text, ran.Note));
    }

    [Fact]
    public void Writes_as_chosen() =>
        Assert.Equal(@"it\'s ""\u00e9\ud83d\ude00""", EscapeTool.Tool.With("it's \"é😀\"", ("quotes", "Single"), ("letters", "Write")).Text);

    [Theory]
    [InlineData(@"a\q", 1)]
    [InlineData(@"""a\q""", 2)]
    [InlineData(@"\u12", 0)]
    [InlineData(@"\u{110000}", 0)]
    [InlineData(@"\u{", 0)]
    [InlineData(@"ab\", 2)]
    public void Shows_what_is_no_escape(string text, int position) =>
        Assert.Equal(position, EscapeTool.Tool.With(text, ("way", "Remove")).Problem?.Position);
}
