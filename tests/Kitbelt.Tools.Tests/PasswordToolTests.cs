using Kitbelt.Tools.Passwords;

namespace Kitbelt.Tools.Tests;

public class PasswordToolTests
{
    [Fact]
    public void Makes_a_strong_one_without_being_asked()
    {
        var ran = PasswordTool.Tool.With("");

        Assert.Equal(20, ran.Text.Length);
        Assert.Equal("Strong, 125 bits", ran.Note);
        Assert.NotEqual(ran.Text, PasswordTool.Tool.With("").Text);
        Assert.True(PasswordTool.Tool.IsSecret);
    }

    [Fact]
    public void Always_has_a_letter_of_each_kind()
    {
        foreach (var password in PasswordTool.Tool.With("1000", ("length", "4")).Text.Split('\n'))
        {
            Assert.Contains(password, char.IsAsciiLetterLower);
            Assert.Contains(password, char.IsAsciiLetterUpper);
            Assert.Contains(password, char.IsAsciiDigit);
            Assert.Contains(password, letter => !char.IsAsciiLetterOrDigit(letter));
        }
    }

    [Theory]
    [InlineData("Letters and digits", "20", @"\A[a-zA-Z0-9]{20}\z", "Strong, 119 bits")]
    [InlineData("Easy", "12", @"\A[a-km-np-z2-9]{12}\z", "Fair, 60 bits")]
    [InlineData("Hex", "64", @"\A[0-9a-f]{64}\z", "Strong, 256 bits")]
    [InlineData("Only digits", "6", @"\A[0-9]{6}\z", "Weak, 20 bits")]
    public void Makes_what_is_chosen(string kind, string length, string pattern, string note)
    {
        var ran = PasswordTool.Tool.With(" 1\n", ("kind", kind), ("length", length));

        Assert.Matches(pattern, ran.Text);
        Assert.Equal(note, ran.Note);
    }

    [Fact]
    public void Uses_every_letter_about_as_often()
    {
        var counts = PasswordTool.Tool.With("1000", ("kind", "Only"), ("length", "128")).Text.Where(char.IsAsciiDigit).CountBy(digit => digit).ToList();

        Assert.Equal(10, counts.Count);
        Assert.All(counts, count => Assert.InRange(count.Value, 12_000, 13_600));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1001")]
    [InlineData("-1")]
    [InlineData("many")]
    public void Takes_only_a_count(string typed) => Assert.Equal("Type a number from 1 to 1,000.", PasswordTool.Tool.With(typed).Problem?.Message);
}
