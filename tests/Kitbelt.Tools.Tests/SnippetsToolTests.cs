using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.Snippets;
using Kitbelt.Tools.Texts;

namespace Kitbelt.Tools.Tests;

public sealed class SnippetsToolTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 27, 9, 5, 0);

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    private TextFiles Files => new(_folder, "snippet");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(";mail", "mail/5/")]
    [InlineData("Hi ;MAIL", "mail/5/")]
    [InlineData(";sig ", "sig/5/ ")]
    [InlineData(";sig.", "sig/5/.")]
    [InlineData(";signature", "signature/10/")]
    [InlineData(";;mail", "mail/5/")]
    [InlineData("(;mail", "mail/5/")]
    [InlineData(";sig;mail", "sig/5/;")]
    [InlineData("mail", "")]
    [InlineData(";sig", "")]
    [InlineData(";sigh ", "")]
    [InlineData(";mai l", "")]
    [InlineData("for (i=0;mail", "")]
    [InlineData("a;mail", "")]
    public void Notices_a_snippet(string typed, string expected)
    {
        var matcher = new SnippetMatcher(["mail", "sig", "signature"]);
        var found = typed.Select(matcher.Type).OfType<TypedSnippet>().FirstOrDefault();

        Assert.Equal(expected, found is null ? "" : $"{found.Name}/{found.Length}/{found.After}");
    }

    [Fact]
    public void Holds_nothing_that_cannot_become_a_snippet()
    {
        var matcher = new SnippetMatcher(["mail"]);

        foreach (var letter in "my secret password; is ;m4il;x")
        {
            matcher.Type(letter);
            Assert.True(matcher.Held.Length == 0 || ";mail".StartsWith(matcher.Held, StringComparison.Ordinal), matcher.Held);
        }
    }

    [Fact]
    public void Follows_a_deleted_letter_and_forgets_after_a_click()
    {
        var matcher = new SnippetMatcher(["mail"]);

        ";mat".ToList().ForEach(letter => matcher.Type(letter));
        Assert.Equal("", matcher.Held);

        " ;mai".ToList().ForEach(letter => matcher.Type(letter));
        matcher.Back();
        Assert.Null(matcher.Type('i'));
        Assert.NotNull(matcher.Type('l'));

        " ;mai".ToList().ForEach(letter => matcher.Type(letter));
        Assert.Equal(";mai", matcher.Held);
        matcher.Forget();
        Assert.Null(matcher.Type('l'));
    }

    [Theory]
    [InlineData("Hi {cursor},\nbye", "Hi ,\nbye", 5)]
    [InlineData("{date:yyyy-MM-dd} {TIME:HH:mm}", "2026-12-27 09:05", 0)]
    [InlineData("<{clipboard}>", "<a{cursor}b>", 0)]
    [InlineData("{cursor}😀e", "😀e", 2)]
    [InlineData("{ date } {other} {date:}", "{ date } {other} {date:}", 0)]
    public void Fills_in_what_changes(string text, string filled, int back) =>
        Assert.Equal(new(filled, back), SnippetText.Fill(text, Now, () => "a{cursor}b"));

    [Fact]
    public void Writes_dates_as_Windows_does() =>
        Assert.Equal(Now.ToString("d", CultureInfo.CurrentCulture), SnippetText.Fill("{date}", Now, () => null).Text);

    [Theory]
    [InlineData(";mail", null)]
    [InlineData(" mail-2_x ", null)]
    [InlineData("", "short name")]
    [InlineData("m", "2 to 30")]
    [InlineData("two words", "only have letters")]
    public void Takes_only_names_that_can_be_typed(string name, string? problem)
    {
        var said = SnippetsTool.Save(name, "text", (typed, text) => Files.Add(typed, text));

        Assert.True(problem is null ? said is null : said!.Contains(problem), said);
        Assert.Equal(problem is null ? 1 : 0, SnippetsTool.Texts(Files).Count);
    }

    [Fact]
    public void Shows_the_snippets_and_whether_they_are_replaced()
    {
        bool? asked = null;
        Assert.Empty(SnippetsTool.List(Files, isOn: false, isOn => asked = isOn));

        Files.Add("mail", "ada@example.com\nAda\n");
        var sections = SnippetsTool.List(Files, isOn: false, isOn => asked = isOn);

        Assert.Equal(("Snippets are off", ";mail"), (sections[0].Rows[0].Name, sections[1].Rows[0].Name));
        Assert.True(Assert.IsType<DoAction>(sections[0].Rows[0].Main).Run().Worked);
        Assert.True(asked);
        Assert.Single(SnippetsTool.List(Files, isOn: false, change: null));
        Assert.Equal("ada@example.com\nAda", SnippetsTool.Texts(Files)["MAIL"]);
    }

    [Fact]
    public void Off_is_the_default() =>
        Assert.False(SnippetsTool.IsOn(new ToolOptions().Of(SnippetsTool.Tool)));
}
