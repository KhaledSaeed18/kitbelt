using System.Diagnostics;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Compare;

namespace Kitbelt.Tools.Tests;

[Collection(Alone.Name)]
public class CompareToolTests
{
    private const string Words = "Word by word";
    private const string Lists = "As lists, in any order";

    [Fact]
    public void Shows_changed_lines_and_marks_the_words()
    {
        var result = Run("one\nthe quick brown fox\nthree", "one\nthe quick red fox\nthree\nfour");

        Assert.Equal(
            """
            1   one
            2 - the quick brown fox
                          ^^^^^
            2 + the quick red fox
                          ^^^
            3   three
            4 + four
            """.ReplaceLineEndings("\n"),
            result.Text);
        Assert.Equal("2 added, 1 removed", result.Note);
    }

    [Fact]
    public void Finds_the_line_that_changed_next_to_a_new_one() =>
        Assert.Equal(
            "1 + zzz\n1 - port = 3000;\n           ^^^^\n2 + port = 8080;\n           ^^^^",
            Run("port = 3000;", "zzz\nport = 8080;").Text);

    [Fact]
    public void Leaves_out_same_lines_far_from_a_change()
    {
        var lines = Enumerable.Range(1, 30).Select(i => $"line {i}").ToArray();
        var first = string.Join('\n', lines);
        lines[14] = "new";
        var second = string.Join('\n', lines);

        var text = Run(first, second).Text;
        Assert.StartsWith("… 11 same lines\n12   line 12\n13   line 13\n14   line 14\n15 - line 15\n15 + new\n16   line 16", text);
        Assert.EndsWith("18   line 18\n… 12 same lines", text);
        Assert.Equal(31, Run(first, second, show: "Everything").Text.Split('\n').Length);
    }

    [Fact]
    public void Starts_a_new_block_with_its_first_line() =>
        Assert.Equal(
            "1   a {\n2   }\n3 + b {\n4 + }\n3   c {\n4   }",
            Run("a {\n}\nc {\n}", "a {\n}\nb {\n}\nc {\n}").Text);

    [Fact]
    public void Keeps_the_marks_below_the_letters_after_a_tab() =>
        Assert.Equal("1 - \tname one\n    \t     ^^^\n1 + \tname two\n    \t     ^^^", Run("\tname one", "\tname two").Text);

    [Theory]
    [InlineData("a b", "a  b", "Only spaces differ")]
    [InlineData("a", "a\n", "Only spaces differ")]
    [InlineData("Name", "name", "Only capitals differ")]
    [InlineData("a", "b", "1 added, 1 removed")]
    public void Says_when_little_differs(string first, string second, string note) =>
        Assert.Equal(note, Run(first, second).Note);

    [Theory]
    [InlineData("a b", "a b", "Nothing", "Both texts are the same.")]
    [InlineData("a = 1\n\nb", "a=1\nb\n", "Spaces and empty lines", "Both texts are the same, apart from spaces and empty lines.")]
    [InlineData("Name", "naME", "Capital letters", "Both texts are the same, apart from capital letters.")]
    [InlineData("A b", "aB", "Both", "Both texts are the same, apart from spaces, empty lines and capital letters.")]
    public void Says_when_nothing_differs(string first, string second, string ignore, string text)
    {
        foreach (var way in (string[])["Line by line", Words])
        {
            var result = Run(first, second, way, ignore: ignore);

            Assert.Equal(text, result.Text);
            Assert.Equal("No differences", result.Note);
        }
    }

    [Theory]
    [InlineData("the quick brown fox", "the quick red fox", "the quick [-brown-]{+red+} fox")]
    [InlineData("a big cat", "one small cat", "[-a big-]{+one small+} cat")]
    [InlineData("a b", "a new b", "a {+new +}b")]
    [InlineData("f(x)", "f(y)", "f([-x-]{+y+})")]
    [InlineData("hi 👋", "hi 👍", "hi [-👋-]{+👍+}")]
    [InlineData("我喜欢茶", "我喜欢水", "我喜欢[-茶-]{+水+}")]
    public void Compares_words(string first, string second, string expected) =>
        Assert.Equal(expected, Run(first, second, Words).Text);

    [Fact]
    public void Compares_words_by_itself_when_the_lines_are_long()
    {
        var text = string.Join(' ', Enumerable.Range(0, 300));
        var result = Run(text, text.Replace(" 150 ", " x "));

        Assert.StartsWith("… ", result.Text);
        Assert.EndsWith(" …", result.Text);
        Assert.Contains("149 [-150-]{+x+} 151", result.Text);
        Assert.Equal("1 added, 1 removed", result.Note);
    }

    [Fact]
    public void Compares_lists_in_any_order()
    {
        const string first = "b\na\n\n c \na";
        const string second = "c\nd\nA";

        Assert.Equal("Only in the first (2)\nb\na\n\nOnly in the second (2)\nd\nA", Run(first, second, Lists).Text);
        Assert.Equal(
            "Only in the first (1)\nb\n\nOnly in the second (1)\nd\n\nIn both (2)\na\nc",
            Run(first, second, Lists, "Everything", "Capital letters").Text);
        Assert.Equal("Both lists hold the same.", Run("a\nb", "b\na\na", Lists).Text);
    }

    [Fact]
    public void Compares_files()
    {
        var path = Path.GetTempFileName();

        try
        {
            File.WriteAllText(path, "one\r\ntwo", Encoding.Unicode);
            Assert.Equal("Both texts are the same.", Run($"\"{path}\"", "one\ntwo").Text);

            File.WriteAllBytes(path, [0x89, (byte)'P', (byte)'N', (byte)'G', 0, 1]);
            Assert.Contains("isn't text, but a PNG image", Run("one", path).Problem?.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Answers_no_when_something_differs()
    {
        Assert.True(Run("a", "b").IsNo);
        Assert.False(Run("a", "a").IsNo);
        Assert.False(Run("a", "A", ignore: "Capital letters").IsNo);
    }

    [Fact]
    public void Waits_for_both_texts()
    {
        Assert.Equal(TextResult.Empty, Run("", ""));
        Assert.Equal("Needs two texts", Run("a", "").Note);
        Assert.Equal("Needs two texts", Run("", "a").Note);
    }

    [Fact]
    public void An_empty_text_counts_when_nothing_more_comes()
    {
        var options = CompareTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);

        TextResult Compare(string first, string second) =>
            CompareTool.Tool.Run(new TextInput(first, "", options) { Second = second, IsComplete = true });

        Assert.Equal("No differences", Compare("", "").Note);
        Assert.Contains("+ a", Compare("", "a").Text);
        Assert.Contains("- a", Compare("a", "").Text);
    }

    /// <summary>Both texts have to come out of the differences again, and there may be no shorter answer.</summary>
    [Fact]
    public void Finds_the_shortest_answer_for_random_lists()
    {
        var random = new Random(20261221);

        for (var i = 0; i < 20_000; i++)
        {
            var letters = random.Next(1, 6);
            var first = Enumerable.Range(0, random.Next(0, 14)).Select(_ => random.Next(letters)).ToArray();
            var second = Enumerable.Range(0, random.Next(0, 14)).Select(_ => random.Next(letters)).ToArray();
            var changes = Differences.Find(first, second);

            AssertFits(first, second, changes);
            Assert.Equal(
                first.Length + second.Length - (2 * LongestInBoth(first, second)),
                changes.Sum(change => change.FirstEnd - change.FirstStart + change.SecondEnd - change.SecondStart));
        }
    }

    [Theory]
    [InlineData(200_000, 1_000_000)]
    [InlineData(200_000, 1000)]
    [InlineData(200_000, 2)]
    public void Stays_quick_when_nothing_fits(int length, int kinds)
    {
        var random = new Random(1);
        var first = Enumerable.Range(0, length).Select(_ => random.Next(kinds)).ToArray();
        var second = Enumerable.Range(0, length).Select(_ => random.Next(kinds)).ToArray();
        var clock = Stopwatch.StartNew();

        AssertFits(first, second, Differences.Find(first, second));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(8), $"It took {clock.Elapsed}.");
    }

    private static void AssertFits(int[] first, int[] second, List<Change> changes)
    {
        var (a, b) = (0, 0);

        foreach (var change in changes.Append(new Change(first.Length, first.Length, second.Length, second.Length)))
        {
            Assert.True(first.AsSpan(a..change.FirstStart).SequenceEqual(second.AsSpan(b..change.SecondStart)));
            (a, b) = (change.FirstEnd, change.SecondEnd);
        }
    }

    private static int LongestInBoth(int[] first, int[] second)
    {
        var lengths = new int[first.Length + 1, second.Length + 1];

        for (var i = 1; i <= first.Length; i++)
        {
            for (var j = 1; j <= second.Length; j++)
            {
                lengths[i, j] = first[i - 1] == second[j - 1]
                    ? lengths[i - 1, j - 1] + 1
                    : Math.Max(lengths[i - 1, j], lengths[i, j - 1]);
            }
        }

        return lengths[first.Length, second.Length];
    }

    [Theory]
    [InlineData("Decide by itself")]
    [InlineData("Word by word")]
    public void Keeps_what_follows_a_change_at_the_very_top(string way)
    {
        var lines = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"line {i}"));
        var end = lines.Replace("line 30", "new");

        Assert.Contains("line 1\n", Run(lines, "top\n" + end, way).Text);
        Assert.Contains("line 3", Run(lines, "top\n" + end, way).Text);
        Assert.DoesNotContain("line 15", Run(lines, "top\n" + end, way).Text);
    }

    private static TextResult Run(
        string first,
        string second,
        string way = "Decide by itself",
        string show = "Only what differs",
        string ignore = "Nothing") =>
        CompareTool.Tool.Run(new TextInput(first, "", new Dictionary<string, string>
        {
            ["way"] = way,
            ["show"] = show,
            ["ignore"] = ignore,
        })
        {
            Second = second,
        });
}
