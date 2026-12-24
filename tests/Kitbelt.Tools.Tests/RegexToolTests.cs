using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Tools.Patterns;

namespace Kitbelt.Tools.Tests;

[Collection(Alone.Name)]
public class RegexToolTests
{
    private const string OnlyMatches = "Only the matches";

    [Fact]
    public void Shows_each_match_with_its_place()
    {
        var result = Run(@"\d+", "a 12\nb 345 6");

        Assert.Equal("1:3       12\n2:3       345\n2:7       6", result.Text);
        Assert.Equal("3 matches", result.Note);
    }

    [Fact]
    public void Shows_the_groups_by_number_and_name() =>
        Assert.Equal(
            "1:1       ada@home\n          1     ada\n          host  home",
            Run(@"(\w+)@(?<host>\w+)", "ada@home").Text);

    [Fact]
    public void Tells_an_empty_group_from_one_that_was_not_used() =>
        Assert.Equal("1:1       a\n          1  (empty)\n          2  (not used)", Run("a(x*)(y)?", "a").Text);

    [Fact]
    public void Shows_line_ends_in_a_match() =>
        Assert.Equal("1:1       a↵\n          b↵", Run(@"a\nb\n", "a\nb\n").Text);

    [Fact]
    public void Finds_empty_matches() =>
        Assert.Equal("1:1       (empty)\n2:1       (empty)", Run("^", "a\nb").Text);

    [Fact]
    public void Shows_only_the_matches_when_asked()
    {
        var result = Run(@"(\d)\d", "10 x 20\n30", show: OnlyMatches);

        Assert.Equal("10\n20\n30", result.Text);
        Assert.Equal("3 matches", result.Note);
    }

    [Theory]
    [InlineData("A", "a A", "Are different", "1 match")]
    [InlineData("A", "a A", "Are the same", "2 matches")]
    [InlineData("/A/", "a A", "Are the same", "1 match")]
    [InlineData("/A/gi", "a A", "Are different", "2 matches")]
    [InlineData("i", "I İ ı", "Are the same", "1 match")]
    public void Knows_when_capital_letters_count(string pattern, string text, string choice, string note) =>
        Assert.Equal(note, Run(pattern, text, letters: choice).Note);

    [Theory]
    [InlineData("^a$", "a\na", true, "2 matches")]
    [InlineData("^a$", "a\na", false, "Nothing found")]
    [InlineData("/^a$/", "a\na", true, "Nothing found")]
    [InlineData("/^a$/m", "a\na", false, "2 matches")]
    [InlineData("/a.a/", "a\na", true, "Nothing found")]
    [InlineData("/a.a/s", "a\na", true, "1 match")]
    public void Knows_what_a_line_is(string pattern, string text, bool eachLine, string note) =>
        Assert.Equal(note, Run(pattern, text, eachLine: eachLine).Note);

    [Theory]
    [InlineData("/a/b/", "x /a/b/ y", "/a/b/")]
    [InlineData(@"/a\/b/", "x /a/b/ y", "a/b")]
    [InlineData("/[/]b/", "x /a/b/ y", "/b")]
    [InlineData("/usr/bin", "x /usr/bin", "/usr/bin")]
    [InlineData("//", "a // b", "//")]
    [InlineData("/", "a/b", "/")]
    [InlineData("/a/ii", "/a/ii", "/a/ii")]
    [InlineData("s/a/b", "s/a/b", "s/a/b")]
    [InlineData("(?P<d>a)(?P=d)", "xaax", "aa")]
    [InlineData(@"\(?P<", "(P<", "(P<")]
    [InlineData("[(?P<]+", "x(P", "(P")]
    public void Reads_patterns_as_they_are_pasted(string pattern, string text, string match) =>
        Assert.StartsWith(match, Run(pattern, text, show: OnlyMatches).Text);

    [Theory]
    [InlineData("s/a/b/", "a cat", "b cbt")]
    [InlineData("s/a/b/g", "a cat", "b cbt")]
    [InlineData("s/A/b/i", "a cat", "b cbt")]
    [InlineData("s/a//", "a cat", " ct")]
    [InlineData("s/^/- /", "x\ny", "- x\n- y")]
    [InlineData(@"s/(\w+) (\w+)/$2 \1/", "one two", "two one")]
    [InlineData("s/(?<x>a)/[$<x>${x}$0$&]/", "a", "[aaaa]")]
    [InlineData(@"s/, /\n/", "a, b", "a\nb")]
    [InlineData(@"s/\//\\/", "a/b", @"a\b")]
    [InlineData(@"s/a/\$1 $$2 \t|/", "a", "$1 $2 \t|")]
    [InlineData(@"s/(a)/\10/", "a", "a0")]
    [InlineData("s/x*/-/", "ab", "-a-b-")]
    [InlineData("s/z/y/", "ab", "ab")]
    public void Replaces(string pattern, string text, string expected) =>
        Assert.Equal(expected, Run(pattern, text).Text);

    [Fact]
    public void Says_how_much_was_replaced()
    {
        Assert.Equal("2 replaced", Run("s/a/b/", "a cat").Note);
        Assert.Equal("Nothing to replace", Run("s/z/b/", "a cat").Note);
    }

    [Theory]
    [InlineData("a(b(c)", 1, "This ( is never closed")]
    [InlineData(@"\((a", 2, "This ( is never closed")]
    [InlineData("a)b", 1, "There is no ( for this )")]
    [InlineData("x[^ab", 1, "This [ is never closed")]
    [InlineData("a|*b", 2, "There is nothing in front of *")]
    [InlineData("a++", 2, "What is in front of + is repeated already")]
    [InlineData(@"ab\q", 2, @"\q has no meaning")]
    [InlineData(@"a\", 1, @"A \ needs something behind it")]
    [InlineData(@"\ka", 2, @"\k needs the name of a group")]
    [InlineData("a{3,2}", 5, "The smaller number comes first")]
    [InlineData("[z-a]", 3, "The range is the wrong way round")]
    [InlineData(@"(a)\2", 4, "There is no group")]
    [InlineData("/a(b/i", 2, "This ( is never closed")]
    [InlineData("s/a)/b/", 3, "There is no ( for this )")]
    [InlineData("(?P<n>a)(b", 8, "This ( is never closed")]
    [InlineData("(?P<n>a)(?P=x)", 8, "There is no group")]
    [InlineData(@"(?P=a\)", 2, "")]
    [InlineData("(?P=a[)", 5, "This [ is never closed")]
    public void Points_at_a_mistake(string pattern, int position, string message)
    {
        // Also while there is no text yet.
        foreach (var text in (string[])["", "abc"])
        {
            var problem = Run(pattern, text).Problem;

            Assert.NotNull(problem);
            Assert.StartsWith(message, problem.Message);
            Assert.Equal(position, problem.Position);
            Assert.True(problem.InField);
        }
    }

    [Theory]
    [InlineData("(a+)+$")]
    [InlineData("(a|aa)+$")]
    [InlineData("s/(a+)+$/b/")]
    [InlineData(@"(.*)*\1x")]
    public void Stops_a_pattern_that_would_run_forever(string pattern)
    {
        var clock = Stopwatch.StartNew();
        var problem = Run(pattern, new string('a', 50) + "!").Problem;

        Assert.StartsWith("This takes too long", problem?.Message);
        Assert.True(problem!.IsAboutAll);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(4), $"It took {clock.Elapsed}.");
    }

    [Theory]
    [InlineData(".", 1_000_001)]
    [InlineData("(?=(.*))", 100_000)]
    [InlineData("s/a/$_/", 100_000)]
    public void Stops_when_there_is_too_much(string pattern, int length) =>
        Assert.StartsWith("This finds too much", Run(pattern, new string('a', length)).Problem?.Message);

    [Theory]
    [InlineData("^", "$_")]
    [InlineData("a+", "$0")]
    public void Never_builds_a_huge_replacement(string pattern, string part)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = Run($"s/{pattern}/{string.Concat(Enumerable.Repeat(part, 1000))}/", new string('a', 100_000));

        Assert.StartsWith("This finds too much", result.Problem?.Message);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
    }

    [Fact]
    public void Takes_a_large_text()
    {
        var text = string.Concat(Enumerable.Range(0, 100_000).Select(i => $"2026-12-20 user{i}@example.com did it\n"));
        var result = Run(@"(?<name>\w+)@example", text, show: OnlyMatches);

        Assert.Equal("100,000 matches", result.Note);
        Assert.EndsWith("\nuser99999@example", result.Text);
        Assert.Equal(text.Replace('@', '#'), Run("s/@/#/", text).Text);
    }

    /// <summary>Looking for the place of each match from the start of the line would take minutes.</summary>
    [Fact]
    public void Is_quick_with_one_long_line() =>
        Assert.Equal("500,000 matches", Run("a", new string('a', 500_000)).Note);

    [Fact]
    public void Refuses_a_pattern_that_is_too_long() =>
        Assert.StartsWith("This pattern is too long", Run(new string('a', 50_001), "a").Problem?.Message);

    [Fact]
    public void Answers_no_when_nothing_is_found()
    {
        Assert.True(Run("b", "a").IsNo);
        Assert.False(Run("a", "a").IsNo);
        Assert.False(Run("s/b/c/", "a").IsNo);
    }

    [Fact]
    public void Gives_nothing_until_there_is_something_to_do()
    {
        Assert.Equal(TextResult.Empty, Run("", ""));
        Assert.Equal(TextResult.Empty, Run("a", ""));
        Assert.Equal("Needs a pattern", Run("", "a").Note);
    }

    [Fact]
    public void An_empty_text_counts_when_nothing_more_comes()
    {
        var options = RegexTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);

        TextResult Find(string pattern) => RegexTool.Tool.Run(new TextInput("", pattern, options) { IsComplete = true });

        Assert.Equal("Needs a pattern", Find("").Note);
        Assert.Equal("1 match", Find("^$").Note);
        Assert.True(Find("a").IsNo);
    }

    [Fact]
    public void Finds_groups_that_dotnet_gets_wrong()
    {
        var result = Run(@".*(?<n1>\w{1,2}\d?(.?)*?){2}", "1\n\nbc");

        Assert.Null(result.Problem);
        Assert.Equal("1 match", result.Note);
    }

    /// <summary>Pieces that mean something in a pattern, in any order.</summary>
    [Fact]
    public void Survives_random_patterns()
    {
        string[] pieces =
        [
            "(", ")", "[", "]", "{", "}", "?", "*", "+", "|", "^", "$", ".", "\\", "/", "s/", "<", ">", "-", ",", ":",
            "=", "!", "#", " ", "a", "b", "1", "2", "\\d", "\\w", "\\b", "\\n", "\\1", "\\k<n>", "(?<n>", "(?P<n>", "(?P=n)",
            "(?:", "(?=", "(?<=", "(?>", "(?i)", "(?x)", "(?#", "(?(1)", "[^", "\\p{L}", "{2,3}", "$1", "$_", "é", "\ud83d", "👋",
        ];
        var random = new Random(20261221);

        for (var i = 0; i < 20_000; i++)
        {
            var pattern = string.Concat(Enumerable.Range(0, random.Next(1, 10)).Select(_ => pieces[random.Next(pieces.Length)]));
            var result = Run(pattern, "ab 12\naab, é👋 (1)", show: i % 2 == 0 ? OnlyMatches : "Matches with places and groups");

            if (result.Problem is { InField: true } problem)
            {
                Assert.InRange(problem.Position, 0, pattern.Length);
            }
        }
    }

    private static TextResult Run(
        string pattern,
        string text,
        string show = "Matches with places and groups",
        string letters = "Are different",
        bool eachLine = true) =>
        RegexTool.Tool.Run(new TextInput(text, pattern, new Dictionary<string, string>
        {
            ["show"] = show,
            ["case"] = letters,
            ["lines"] = eachLine ? "The start and end of each line" : "The start and end of the whole text",
        }));
}
