using Kitbelt.Core;
using Kitbelt.Tools.Own;

namespace Kitbelt.Tools.Tests;

public sealed class OwnToolsTests : IDisposable
{
    private readonly string _settings = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    private string Folder => OwnTools.FolderIn(_settings);

    public void Dispose() => Directory.Delete(_settings, recursive: true);

    [Fact]
    public void Without_a_folder_there_are_none()
    {
        Assert.Empty(Read().Tools);
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void A_folder_with_a_tool_json_is_a_tool_that_waits_to_be_asked()
    {
        Write("My Slug", """{ "name": "Slug", "run": "node slug.js" }""");
        Directory.CreateDirectory(Path.Combine(Folder, "notes"));

        var tool = Assert.Single(Read().Tools);

        Assert.Equal(("own-my-slug", "my-slug", "Slug", "Runs node slug.js"), (tool.Id, tool.Command, tool.Name, tool.Description));
        Assert.Equal((ToolGroups.Mine, true), (tool.Group, tool.RunsWhenAsked));
        Assert.Empty(Read().Problems);
    }

    [Fact]
    public void A_mistake_in_one_leaves_the_others()
    {
        Write("good", """{ "name": "Good", "run": "echo hi" }""");
        Write("bad", "{");
        Write("???".Replace('?', 'ü'), """{ "name": "No letters", "run": "echo hi" }""");

        var all = Read();

        Assert.Equal(["Good"], all.Tools.Select(tool => tool.Name));
        Assert.Equal(["bad", "üüü"], all.Problems.Keys.Order());
    }

    [Theory]
    [InlineData("json", "a built-in tool")]
    [InlineData("help", "a built-in tool")]
    [InlineData("my slug", "the folder my-slug")]
    public void A_command_belongs_to_one_tool(string folder, string owner)
    {
        Write("my-slug", """{ "name": "First", "run": "echo hi" }""");
        Write(folder, """{ "name": "Second", "run": "echo hi" }""");

        var all = Read();

        Assert.Single(all.Tools);
        Assert.Contains(all.Problems.Values, problem => problem.Contains("belongs to") && (problem.Contains(owner) || folder == "my slug"));
    }

    [Theory]
    [InlineData("echo hi", "hi", null, false)]
    [InlineData("exit /b 0", "", "Done, nothing to show", false)]
    [InlineData("echo hi& echo oh 1>&2", "hi", "It also wrote warnings", false)]
    [InlineData("echo no& exit /b 2", "no", "Ended with code 2", true)]
    public void What_a_script_writes_is_the_result(string run, string text, string? note, bool isNo)
    {
        var result = Run(run);

        Assert.Equal((text, note, isNo), (result.Text.Trim(), result.Note, result.IsNo));
        Assert.Null(result.Problem);
    }

    [Theory]
    [InlineData("echo oh no 1>&2& exit /b 1", "oh no")]
    [InlineData("exit /b 7", "code 7")]
    [InlineData("no-such-program-here", "no-such-program-here")]
    public void Why_a_script_failed_is_the_mistake(string run, string reason)
    {
        var problem = Run(run).Problem;

        Assert.Contains(reason, problem!.Message);
        Assert.True(problem.IsAboutAll);
    }

    [Fact]
    public void A_live_tool_does_not_run_before_something_is_typed()
    {
        Write("live", """{ "name": "Live", "run": "echo ran", "live": true }""");
        var tool = Read().Tools[0];

        Assert.False(tool.RunsWhenAsked);
        Assert.Equal("", tool.Run(new("", "", new Dictionary<string, string>())).Text);
        Assert.Equal("ran", tool.Run(new("a", "", new Dictionary<string, string>())).Text);
    }

    [Fact]
    public void A_new_tool_is_a_folder_named_after_it()
    {
        Assert.Equal((Path.Combine(Folder, "make-a-slug"), null), OwnTools.Add(Folder, "Make a slug!", "node \"é.js\"", ToolList.All));

        var tool = Assert.Single(Read().Tools);
        Assert.Equal(("Make a slug!", "Runs node \"é.js\""), (tool.Name, tool.Description));
        Assert.Contains("already", OwnTools.Add(Folder, "make a SLUG", "x", ToolList.All).Problem);
    }

    [Theory]
    [InlineData("", "x", "\"name\" is missing")]
    [InlineData("a", " ", "\"run\" is missing")]
    [InlineData("JSON", "x", "already a tool")]
    [InlineData("Help", "x", "already a tool")]
    [InlineData("你好", "x", "letters from a to z")]
    [InlineData("Nul", "x", "Windows keeps the name nul")]
    [InlineData("COM1!", "x", "Windows keeps the name com1")]
    public void A_new_tool_that_cannot_work_is_refused(string name, string run, string reason)
    {
        Assert.Contains(reason, OwnTools.Add(Folder, name, run, ToolList.All).Problem);
        Assert.False(Directory.Exists(Folder));
    }

    [Theory]
    [InlineData("Crème brûlée, 2 ways!", "-", "creme-brulee-2-ways")]
    [InlineData("One title\nAnd two", "_", "one_title\nand_two")]
    public void The_example_works(string titles, string separator, string slugs)
    {
        var example = Assert.Single(OwnTools.Read(Examples(), ToolList.All).Tools);

        Assert.Equal(slugs, example.Run(new(titles, "", new Dictionary<string, string> { ["separator"] = separator })).Text);
        Assert.Contains("no title", example.Run(new("", "", new Dictionary<string, string>())).Problem!.Message);
    }

    private static string Examples()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(folder.FullName, "Kitbelt.slnx")))
        {
            folder = folder.Parent!;
        }

        return Path.Combine(folder.FullName, "examples");
    }

    private OwnToolList Read() => OwnTools.Read(Folder, ToolList.All);

    private TextResult Run(string command)
    {
        Write("a", System.Text.Json.JsonSerializer.Serialize(new { name = "A", run = command }));
        return Read().Tools[0].Run(new("", "", new Dictionary<string, string>()));
    }

    private void Write(string name, string json)
    {
        var place = Directory.CreateDirectory(Path.Combine(Folder, name)).FullName;
        File.WriteAllText(Path.Combine(place, "tool.json"), json);
    }
}
