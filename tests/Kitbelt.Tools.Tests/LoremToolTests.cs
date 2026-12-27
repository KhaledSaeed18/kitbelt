using Kitbelt.Tools.Lorem;

namespace Kitbelt.Tools.Tests;

public class LoremToolTests
{
    [Fact]
    public void Makes_a_paragraph_without_being_asked()
    {
        var text = LoremTool.Tool.With("").Text;

        Assert.StartsWith("Lorem ipsum dolor sit amet, consectetur adipiscing elit. ", text);
        Assert.EndsWith(".", text);
        Assert.DoesNotContain('\n', text);
        Assert.NotEqual(text, LoremTool.Tool.With("").Text);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("3")]
    [InlineData("8")]
    [InlineData("500")]
    public void Makes_as_many_words(string count)
    {
        var words = LoremTool.Tool.With(count, ("kind", "Words")).Text.Split(' ');

        Assert.Equal(count, words.Length.ToString());
        Assert.Equal("lorem", words[0]);
    }

    [Fact]
    public void Makes_as_many_sentences_and_paragraphs()
    {
        Assert.Equal(12, LoremTool.Tool.With("12", ("kind", "Sentences")).Text.Count(letter => letter == '.'));
        Assert.Equal(5, LoremTool.Tool.With("5").Text.Split("\n\n").Length);
        Assert.All(LoremTool.Tool.With("5", ("form", "HTML")).Text.Split('\n'), line => Assert.Matches(@"\A<p>[A-Z][^<]+\.</p>\z", line));
    }

    [Fact]
    public void Takes_only_a_count() => Assert.NotNull(LoremTool.Tool.With("a lot").Problem);
}
