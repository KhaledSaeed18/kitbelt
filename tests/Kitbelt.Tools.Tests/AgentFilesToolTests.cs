using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class AgentFilesToolTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private readonly AgentFolder _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Shows_all_projects_first_and_then_the_last_used()
    {
        _pc.Write("me/.claude/CLAUDE.md");
        _pc.Write("me/old/CLAUDE.md");
        _pc.Write("me/shop/.mcp.json", """{"mcpServers": {"docs": {"url": "https://mcp.example.com/x"}, "github": {"command": "npx"}}}""");
        _pc.Write("me/shop/.claude/settings.json", """{"disabledMcpjsonServers": ["docs"], "hooks": {"Stop": [{"hooks": [{"command": "node"}, {"command": "node"}]}]}}""");
        _pc.Write("me/shop/.claude/skills/release/SKILL.md", "---\ndescription: Prepares a release\n---");
        _pc.Write("me/shop/CLAUDE.md");
        _pc.Place("me/empty");

        var sections = List("old", "shop", "empty");

        Assert.Equal(["All projects", "shop", "old"], sections.Select(section => section.Name));
        Assert.Equal([null, _pc.PathOf("me/shop"), _pc.PathOf("me/old")], sections.Select(section => section.Note));
        Assert.Equal(
            [
                "Instructions | CLAUDE.md | Claude Code, OpenCode | 4 bytes",
                "MCP server | docs | Claude Code: at mcp.example.com | off",
                "MCP server | github | Claude Code: starts npx | ",
                "Skill | release | Claude Code, OpenCode: Prepares a release | 39 bytes",
                "Hook | Stop | Claude Code: starts node | ",
                "Hook | Stop | Claude Code: starts node | ",
            ],
            sections[1].Rows.Select(row => $"{row.Mark} | {row.Name} | {row.Detail} | {row.Value}"));

        var ids = sections.SelectMany(section => section.Rows).Select(row => row.Id).ToArray();
        Assert.Equal(ids.Distinct(), ids);
    }

    [Fact]
    public void Shows_the_files_for_all_projects_once_when_an_agent_was_used_in_the_home_folder()
    {
        _pc.Write("me/.claude.json", $$"""
            {"mcpServers": {"a": {"command": "npx"} }, "projects": {"{{_pc.Home.Replace('\\', '/')}}": {"mcpServers": {"a": {"command": "uvx"} } } } }
            """);
        _pc.Write("me/.claude/CLAUDE.md");
        _pc.Write("me/.claude/rules/a.md");
        _pc.Write("me/.claude/settings.json", """{"hooks": {"Stop": [{"hooks": [{"command": "node"}]}]}}""");
        _pc.Write("me/.claude/skills/b/SKILL.md");
        _pc.Write("me/.claude/commands/c.md");
        _pc.Write("me/.agents/skills/d/SKILL.md");
        _pc.Write("me/.codex/config.toml", "mcp_servers.e.command = 'npx'");

        var sections = List();

        Assert.Equal(8, sections[0].Rows.Count);
        Assert.Equal(["All projects", "me"], sections.Select(section => section.Name));

        var own = Assert.Single(sections[1].Rows);
        Assert.Equal(("a", "Claude Code: starts uvx"), (own.Name, own.Detail));
    }

    [Fact]
    public void Opens_and_copies_only_paths()
    {
        var file = _pc.Write("me/shop/CLAUDE.md");
        _pc.Write("me/.claude/skills/synced/account/a/SKILL.md");
        var sections = List("shop");

        var row = Assert.Single(sections[1].Rows);
        Assert.Equal(new OpenAction("Open file", file), row.Main);
        Assert.Equal([new OpenAction("Open folder", _pc.PathOf("me/shop") + @"\"), new CopyAction("Copy its path", file)], row.More);

        var synced = Assert.Single(sections[0].Rows);
        Assert.Equal(new OpenAction("Open folder", _pc.PathOf("me/.claude/skills/synced") + @"\"), synced.Main);
        Assert.Equal(["Copy its path"], synced.More.Select(action => action.Name));
    }

    [Fact]
    public void Finds_a_kind_by_its_name()
    {
        _pc.Write("me/shop/.mcp.json", """{"mcpServers": {"docs": {}}}""");
        _pc.Write("me/shop/.claude/settings.json", """{"hooks": {"Stop": [{"hooks": [{}]}]}}""");
        _pc.Write("me/shop/CLAUDE.md");
        var sections = List("shop");

        Assert.Equal("docs", Find("mcp"));
        Assert.Equal("Stop", Find("hook"));
        Assert.Equal("CLAUDE.md", Find("shop instructions"));

        string Find(string typed) => Assert.Single(Assert.Single(ListSearch.FindWhole(sections, typed)).Rows).Name;
    }

    [Fact]
    public void Says_so_when_there_is_nothing()
    {
        Assert.Empty(List());
        Assert.StartsWith("No agent files found.", AgentFilesTool.Tool.NothingFound(""), StringComparison.Ordinal);
    }

    /// <param name="projects">The last one is the last used.</param>
    private IReadOnlyList<ListSection> List(params string[] projects) =>
        AgentFilesTool.List(
            _pc.Homes,
            [.. projects.Select((name, day) => new FoundProject(new Project(_pc.Place($"me/{name}").Folder), Now.AddDays(day)))],
            new SettingsFiles());
}
