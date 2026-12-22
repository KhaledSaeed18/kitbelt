using Kitbelt.Core;
using Kitbelt.Tools;
using Kitbelt.Tools.Own;

namespace Kitbelt.Cli.Tests;

public sealed class OwnToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_script_gets_its_text_from_an_argument_or_a_pipe()
    {
        Add("find-x", """{ "name": "Find x", "run": "findstr x" }""");

        Assert.Equal(new Ran(0, "axb\n", ""), Run(null, "find-x", "axb"));
        Assert.Equal(new Ran(0, "x & y\n", ""), Run("a\nx & y\n", "find-x"));
    }

    [Fact]
    public void One_that_waits_to_be_asked_needs_no_text()
    {
        Add("hi", """{ "name": "Hi", "run": "echo hi" }""");
        Add("live", """{ "name": "Live", "run": "echo hi", "live": true }""");

        Assert.Equal("hi\n", Run(null, "hi").Output);
        Assert.Equal(KitbeltCommand.WrongUsage, Run(null, "live").Code);
    }

    [Fact]
    public void Options_reach_the_script()
    {
        Add("say", """{ "name": "Say", "run": "echo %KITBELT_KIND_OF_WORD%", "options": [{ "name": "Kind of word", "choices": ["long", "short"] }] }""");

        Assert.Equal("long\n", Run(null, "say").Output);
        Assert.Equal("short\n", Run(null, "say", "--kind-of-word", "sh").Output);
        Assert.Contains("--kind-of-word", Run(null, "say", "--help").Output);
    }

    [Fact]
    public void A_mistake_in_a_script_is_a_no()
    {
        Add("bad", """{ "name": "Bad", "run": "echo oh no 1>&2& exit /b 5" }""");

        var ran = Run(null, "bad");

        Assert.Equal((1, "", "kitbelt bad: oh no\n"), (ran.Code, ran.Output, ran.Notes));
    }

    [Fact]
    public void One_that_cannot_be_used_says_why()
    {
        Add("broken", "{");
        Add("fine", """{ "name": "Fine", "run": "echo hi" }""");

        Assert.Contains("line 1", Run(null, "broken").Notes);
        var all = Run(null);
        Assert.Contains("fine", all.Output);
        Assert.Contains("My tools", all.Output);
        Assert.Contains("broken can't be used", all.Notes);
        Assert.Equal(0, all.Code);
    }

    private void Add(string name, string json) =>
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, name)).FullName, OwnTools.FileName), json);

    private Ran Run(string? pipe, params string[] typed)
    {
        var own = OwnTools.Read(_folder, ToolList.All);
        return Ran.Command(
            typed, pipe is null ? null : System.Text.Encoding.UTF8.GetBytes(pipe), tools: [.. ToolList.All, .. own.Tools], problems: own.Problems);
    }
}
