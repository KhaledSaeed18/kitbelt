using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class InstructionFilesTests : IDisposable
{
    private readonly AgentFolder _pc = new();

    public void Dispose() => _pc.Dispose();

    // The files that are there, and who reads what.
    [Theory]
    [InlineData("CLAUDE.md", "CLAUDE.md: Claude Code, OpenCode")]
    [InlineData("AGENTS.md", "AGENTS.md: Claude Code, Codex, OpenCode")]
    [InlineData("CLAUDE.md AGENTS.md", "CLAUDE.md: Claude Code", "AGENTS.md: Codex, OpenCode")]
    [InlineData("CLAUDE.local.md AGENTS.md", "CLAUDE.local.md: Claude Code", "AGENTS.md: Codex, OpenCode")]
    [InlineData(".claude/CLAUDE.md AGENTS.md", @".claude\CLAUDE.md: Claude Code", "AGENTS.md: Codex, OpenCode")]
    [InlineData(".claude/rules/web/css.md AGENTS.md", "AGENTS.md: Claude Code, Codex, OpenCode", @".claude\rules\web\css.md: Claude Code")]
    [InlineData("AGENTS.override.md AGENTS.md", "AGENTS.override.md: Codex", "AGENTS.md: Claude Code, OpenCode")]
    [InlineData(".claude/AGENTS.md", @".claude\AGENTS.md: Claude Code")]
    [InlineData("README.md .claude/rules/notes.txt")]
    public void Tells_who_reads_what_in_a_project(string files, params string[] expected)
    {
        foreach (var file in files.Split(' '))
        {
            _pc.Write($"me/shop/{file}");
        }

        Assert.Equal(expected, In("me/shop"));
    }

    [Fact]
    public void Looks_for_a_claude_file_in_the_folders_above()
    {
        _pc.Write("me/code/CLAUDE.md");
        _pc.Write("me/code/shop/AGENTS.md");

        Assert.Equal(["AGENTS.md: Codex, OpenCode"], In("me/code/shop"));
    }

    [Fact]
    public void Does_not_count_the_claude_file_for_all_projects()
    {
        _pc.Write("me/.claude/CLAUDE.md");
        _pc.Write("me/shop/AGENTS.md");

        Assert.Equal(["AGENTS.md: Claude Code, Codex, OpenCode"], In("me/shop"));
    }

    [Fact]
    public void An_empty_override_hides_nothing()
    {
        _pc.Write("me/shop/AGENTS.override.md", "");
        _pc.Write("me/shop/AGENTS.md");

        Assert.Equal(["AGENTS.md: Claude Code, Codex, OpenCode"], In("me/shop"));
    }

    [Fact]
    public void Reads_less_in_a_folder_that_is_only_above()
    {
        _pc.Write("me/code/AGENTS.md");
        _pc.Write("code/AGENTS.md");
        _pc.Write("work/CLAUDE.md");

        Assert.Equal(["AGENTS.md: Claude Code, OpenCode"], In("me/code", isStart: false));
        Assert.Equal(["AGENTS.md: Claude Code"], In("code", isStart: false));
        Assert.Equal(["CLAUDE.md: Claude Code"], In("work", isStart: false));
    }

    [Fact]
    public void Finds_those_for_all_projects()
    {
        _pc.Write("me/.claude/CLAUDE.md");
        _pc.Write("me/.claude/rules/style.md");
        _pc.Write("me/.codex/AGENTS.md");
        Assert.Equal(["CLAUDE.md: Claude Code, OpenCode", @"rules\style.md: Claude Code", "AGENTS.md: Codex"], ForAll());

        _pc.Write("me/.config/opencode/AGENTS.md");
        _pc.Write("me/.codex/AGENTS.override.md");
        Assert.Equal(
            ["CLAUDE.md: Claude Code", @"rules\style.md: Claude Code", "AGENTS.override.md: Codex", "AGENTS.md: ", "AGENTS.md: OpenCode"],
            ForAll());
    }

    [Fact]
    public void Opencode_reads_the_usual_file_also_when_claude_uses_another_folder()
    {
        _pc.Write("me/.claude/CLAUDE.md");
        _pc.Write("work/CLAUDE.md");
        var homes = _pc.Homes with { Claude = _pc.PathOf("work") };

        Assert.Equal(["CLAUDE.md: Claude Code", "CLAUDE.md: OpenCode"], InstructionFiles.ForAll(homes).Select(Text));
    }

    [Fact]
    public void Knows_the_size() =>
        Assert.Equal(4, InstructionFiles.In(Placed(), _pc.Homes).Single().Size);

    private AgentPlace Placed()
    {
        _pc.Write("me/shop/CLAUDE.md");
        return _pc.Place("me/shop");
    }

    private string[] In(string folder, bool isStart = true) => [.. InstructionFiles.In(_pc.Place(folder, isStart), _pc.Homes).Select(Text)];

    private string[] ForAll() => [.. InstructionFiles.ForAll(_pc.Homes).Select(Text)];

    private static string Text(AgentItem item) => $"{item.Name}: {string.Join(", ", item.Agents)}";
}
