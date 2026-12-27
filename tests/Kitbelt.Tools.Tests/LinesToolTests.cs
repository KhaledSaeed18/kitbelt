using Kitbelt.Tools.Lines;

namespace Kitbelt.Tools.Tests;

public class LinesToolTests
{
    [Fact]
    public void Shows_one_line_in_all_cases() => Assert.Equal(
        """
        camelCase      userProfileId
        PascalCase     UserProfileId
        snake_case     user_profile_id
        CONSTANT_CASE  USER_PROFILE_ID
        kebab-case     user-profile-id
        url-slug       user-profile-id
        UPPERCASE      USER PROFILE ID
        lowercase      user profile id
        Title Case     User Profile Id
        Sentence case  User profile id
        """.ReplaceLineEndings("\n"),
        LinesTool.Tool.With("user profile id\n").Text);

    [Theory]
    [InlineData("userName", "user name")]
    [InlineData("parseHTMLFile", "parse html file")]
    [InlineData("SHA256Hash", "sha256 hash")]
    [InlineData("  --a__b.c/d  ", "a b c d")]
    [InlineData("HTTP", "http")]
    [InlineData("Don't stop", "dont stop")]
    [InlineData("Größe ändern", "größe ändern")]
    [InlineData("cafe\u0301 bar", "cafe\u0301 bar")]
    [InlineData("rock 'n' roll", "rock n roll")]
    [InlineData("👍 good 👍", "good")]
    public void Finds_the_words(string text, string words) =>
        Assert.Equal(words, string.Join(' ', LetterCase.Words(text)).ToLowerInvariant());

    [Theory]
    [InlineData("url-slug", "Crème brûlée & Öl: 50 % für Straße!", "creme-brulee-ol-50-fur-strasse")]
    [InlineData("Title", "the QUICK brown fox's 2nd jump", "The Quick Brown Fox's 2nd Jump")]
    [InlineData("Sentence", "HELLO THERE. HOW ARE YOU? version 1.5 is out", "Hello there. How are you? Version 1.5 is out")]
    [InlineData("camel", "first line\nsecond line", "firstLine\nsecondLine")]
    [InlineData("UPPER", "a\r\nb\r\n", "A\nB\n")]
    [InlineData("kebab", "???", "")]
    public void Writes_the_chosen_case(string to, string text, string result) =>
        Assert.Equal(result, LinesTool.Tool.With(text, ("to", to)).Text);

    [Theory]
    [InlineData("Sort from A", "file 1\nFile 2\nfile 10\n")]
    [InlineData("Sort from Z", "file 10\nFile 2\nfile 1\n")]
    [InlineData("Turn", "File 2\nfile 1\nfile 10\n")]
    [InlineData("Keep", "file 10\nfile 1\nFile 2\n")]
    public void Puts_lines_in_order(string order, string result) =>
        Assert.Equal(result, LinesTool.Tool.With("file 10\nfile 1\nFile 2\n", ("order", order)).Text);

    [Theory]
    [InlineData("Nothing", "a\n\nb\n \na  \nA", null)]
    [InlineData("Empty", "a\nb\na  \nA", "2 removed")]
    [InlineData("Duplicates", "a\n\nb\nA", "2 removed")]
    [InlineData("Duplicates and", "a\nb\nA", "3 removed")]
    public void Removes_lines(string remove, string result, string? note)
    {
        var ran = LinesTool.Tool.With("a\n\nb\n \na  \nA", ("remove", remove));

        Assert.Equal(result, ran.Text);
        Assert.Equal(note ?? "Choose under Options", ran.Note);
    }

    [Fact]
    public void Does_several_things_at_once() =>
        Assert.Equal("ALPHA\nBETA", LinesTool.Tool.With("beta\nalpha\n\nbeta", ("to", "UPPER"), ("order", "Sort from A"), ("remove", "Duplicates and")).Text);
}
