using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class HookFilesTests : IDisposable
{
    private readonly AgentFolder _pc = new();
    private readonly SettingsFiles _files = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Reads_the_hooks_of_claude()
    {
        _pc.Write("me/.claude/settings.json", """{"hooks": {"Stop": [{"hooks": [{"type": "command", "command": "python done.py"}]}]}}""");
        _pc.Write("me/.claude/settings.local.json", """{"hooks": {"Stop": [{"hooks": [{"command": "node"}]}]}}""");
        _pc.Write("me/shop/.claude/settings.json", """
            {"hooks": {"PreToolUse": [
              {"matcher": "Edit|Write", "hooks": [{"type": "command", "command": "node", "args": ["x"]}, {"type": "http", "url": "http://localhost:8080/x"}]},
              {"matcher": "*", "hooks": [{"type": "prompt", "prompt": "x"}, {"type": "mcp_tool", "server": "scanner", "tool": "x"}]}]}}
            """);
        _pc.Write("me/shop/.claude/settings.local.json", """{"hooks": {"SessionStart": [{"hooks": [{"type": "command"}]}]}}""");

        Assert.Equal(["Stop: Claude Code, starts python"], ForAll());
        Assert.Equal(
            [
                "PreToolUse, Edit|Write: Claude Code, starts node",
                "PreToolUse, Edit|Write: Claude Code, at localhost",
                "PreToolUse: Claude Code, asks a model",
                "PreToolUse: Claude Code, asks the server scanner",
                "SessionStart: Claude Code",
            ],
            In("me/shop"));
        Assert.Empty(In("me/shop", isStart: false));
    }

    [Fact]
    public void Reads_the_hooks_of_codex()
    {
        _pc.Write("me/.codex/hooks.json", """{"hooks": {"Stop": [{"hooks": [{"type": "command", "command": "python3 x", "commandWindows": "py x"}]}]}}""");
        _pc.Write("me/shop/.codex/config.toml", """
            [[hooks.PreToolUse]]
            matcher = "^Bash$"
            [[hooks.PreToolUse.hooks]]
            type = "command"
            command = 'python3 "x y.py"'
            [hooks.state."x"]
            enabled = false
            """);

        Assert.Equal(["Stop: Codex, starts py"], ForAll());
        Assert.Equal(["PreToolUse, ^Bash$: Codex, starts python3"], In("me/shop"));
    }

    // What is in the settings for all projects, and in those of the project.
    [Theory]
    [InlineData("true", null, true, true)]
    [InlineData("true", "false", true, false)]
    [InlineData(null, "true", false, true)]
    [InlineData("5", "[]", false, false)]
    public void Shows_when_all_are_switched_off(string? all, string? project, bool isOffForAll, bool isOffInProject)
    {
        const string hooks = """ "hooks": {"Stop": [{"hooks": [{"command": "node"}]}]}""";
        _pc.Write("me/.claude/settings.json", $$"""{ {{(all is null ? "" : $"\"disableAllHooks\": {all},")}} {{hooks}} }""");
        _pc.Write("me/shop/.claude/settings.json", $$"""{ {{(project is null ? "" : $"\"disableAllHooks\": {project},")}} {{hooks}} }""");

        Assert.Equal(isOffForAll, Assert.Single(HookFiles.ForAll(_pc.Homes, _files)).IsOff);
        Assert.Equal(isOffInProject, Assert.Single(HookFiles.In(_pc.Place("me/shop"), _pc.Homes, _files)).IsOff);
    }

    [Fact]
    public void Shows_when_those_of_codex_are_switched_off()
    {
        _pc.Write("me/.codex/config.toml", "[features]\nhooks = false");
        _pc.Write("me/shop/.codex/hooks.json", """{"hooks": {"Stop": [{"hooks": [{"command": "node"}]}]}}""");

        Assert.Equal(["Stop: Codex, starts node, off"], In("me/shop"));

        _pc.Write("me/shop/.codex/config.toml", "features.hooks = true");
        Assert.Equal(["Stop: Codex, starts node"], In("me/shop"));
    }

    [Theory]
    [InlineData("""{"hooks": []}""")]
    [InlineData("""{"hooks": {"Stop": {}, "a": [5], "b": [{"hooks": 5}], "c": [{"hooks": ["x", null]}]}}""")]
    [InlineData("5")]
    public void Finds_nothing_in_other_values(string text)
    {
        _pc.Write("me/.claude/settings.json", text);
        _pc.Write("me/.codex/hooks.json", text);

        Assert.Empty(ForAll());
    }

    [Fact]
    public void Says_which_line_is_wrong()
    {
        _pc.Write("me/.claude/settings.json", "{\n\"env\": SECRET-1");

        Assert.Equal(["settings.json: Claude Code, can't be read: line 2"], ForAll());
    }

    private string[] ForAll() => [.. HookFiles.ForAll(_pc.Homes, _files).Select(Text)];

    private string[] In(string folder, bool isStart = true) => [.. HookFiles.In(_pc.Place(folder, isStart), _pc.Homes, _files).Select(Text)];

    private static string Text(AgentItem item) =>
        $"{item.Name}: {string.Join(", ", [.. item.Agents, .. new[] { item.About, item.IsOff ? "off" : null }.OfType<string>()])}";
}
