using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class McpServersTests : IDisposable
{
    private readonly AgentFolder _pc = new();
    private readonly SettingsFiles _files = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Reads_the_servers_of_claude()
    {
        State("""
            {"mcpServers": {"github": {"command": "npx", "args": ["-y", "x"]}},
             "projects": {"SHOP": {"mcpServers": {"docs": {"type": "http", "url": "https://mcp.example.com/mcp"}, "old one": {"command": "node"}},
                                   "disabledMcpServers": ["old one", "github", "shared"], "disabledMcpjsonServers": ["files"]}}}
            """);
        _pc.Write("me/shop/.mcp.json", """{"mcpServers": {"files": {"command": "uvx"}, "shared": {"command": "uvx"}}}""");

        Assert.Equal(["github: Claude Code, starts npx"], ForAll());
        Assert.Equal(
            [
                "docs: Claude Code, at mcp.example.com",
                "old one: Claude Code, starts node, off",
                "files: Claude Code, starts uvx, off",
                "shared: Claude Code, starts uvx",
            ],
            In("me/shop"));
        Assert.Empty(In("me/other"));
        Assert.Empty(In("me/shop", isStart: false));
    }

    [Theory]
    [InlineData("{\n\"mcpServers\": {\n  \"a\": {\"env\": {\"KEY\": \"SECRET-1\" \"x\"}}}}", "can't be read: line 3")]
    [InlineData("{\"mcpServers\": {\"a\": {\"env\": \"SECRET-1", "can't be read: line 1")]
    [InlineData("SECRET-1", "can't be read: line 1")]
    public void Says_which_line_is_wrong(string text, string problem)
    {
        _pc.Write("me/shop/.mcp.json", text);

        Assert.Equal([$".mcp.json: Claude Code, {problem}"], In("me/shop"));
    }

    [Fact]
    public void Survives_half_an_emoji() =>
        Assert.Equal("can't be read", Assert.Throws<SettingsMistake>(() => SettingsFiles.Json("{\"a\": \"\ud83d\"}")).Message);

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"mcpServers": []}""")]
    [InlineData("""{"mcpServers": {"a": "npx", "b": null, "c": 5}}""")]
    [InlineData("""{"mcpServers": {"\ud83d": {"command": "npx"}}}""")]
    public void Finds_nothing_in_other_values(string text)
    {
        State(text);
        _pc.Write("me/shop/.mcp.json", text);

        Assert.Empty(ForAll());
        Assert.Empty(In("me/shop"));
    }

    [Theory]
    [InlineData("""{"command": 5, "url": []}""")]
    [InlineData("""{"command": {"a": 1}}""")]
    [InlineData("""{"command": [5]}""")]
    [InlineData("""{"command": "\ud83d"}""")]
    [InlineData("{}")]
    public void Shows_a_server_that_says_nothing_about_itself(string server)
    {
        State($$"""{"mcpServers": {"a": {{server}}}, "projects": 5}""");

        Assert.Equal(["a: Claude Code"], ForAll());
    }

    [Theory]
    [InlineData("me/.claude/settings.json")]
    [InlineData("me/shop/.claude/settings.json")]
    [InlineData("me/shop/.claude/settings.local.json")]
    public void Any_settings_file_can_switch_a_server_of_a_project_off(string file)
    {
        _pc.Write("me/shop/.mcp.json", """{"mcpServers": {"a": {"command": "npx"}, "b": {}}}""");
        _pc.Write(file, """{"disabledMcpjsonServers": ["a", 5]}""");

        Assert.Equal(["a: Claude Code, starts npx, off", "b: Claude Code"], In("me/shop"));
    }

    [Fact]
    public void Reads_the_servers_of_opencode()
    {
        _pc.Write("me/.config/opencode/opencode.jsonc", """
            {
              // Two ways to write it, side by side.
              "mcp": {
                "timeout": {"startup": 5},
                "servers": {
                  "new": {"type": "local", "command": ["npx", "-y", "x"], "environment": {"A": "b"},},
                  "resting": {"type": "remote", "url": "https://mcp.example.com/mcp", "disabled": true},
                },
                "old": {"type": "local", "command": ["uvx"], "enabled": false},
              },
            }
            """);
        _pc.Write("me/shop/opencode.json", """{"mcp": {"servers": {"type": "remote", "url": "https://a.example.com"}, "b": {"type": "local", "enabled": true}}}""");
        _pc.Write("me/shop/.opencode/opencode.json", "{\n\"mcp\": SECRET-1");

        Assert.Equal(["new: OpenCode, starts npx", "resting: OpenCode, at mcp.example.com, off", "old: OpenCode, starts uvx, off"], ForAll());

        string[] shop = ["servers: OpenCode, at a.example.com", "b: OpenCode", "opencode.json: OpenCode, can't be read: line 2"];
        Assert.Equal(shop, In("me/shop"));
        Assert.Equal(shop, In("me/shop", isStart: false));
    }

    [Fact]
    public void Reads_the_servers_of_codex()
    {
        _pc.Write("me/.codex/config.toml", """
            model = "x"
            [mcp_servers.github]
            command = "npx"
            args = ["-y", "x"]
            [mcp_servers.github.env]
            KEY = "a"
            [mcp_servers."my docs. new"]
            url = 'https://mcp.example.com/mcp'
            enabled = false
            [mcp_servers.other]
            command = 'C:\tools\run.exe'
            startup_timeout_sec = 1.5
            [projects.'C:\code\shop']
            trust_level = "trusted"
            """);
        _pc.Write("me/shop/.codex/config.toml", "[mcp_servers.a]\ncommand = \"npx\"\nenv = { KEY = \"SECRET-1 }");

        Assert.Equal(
            ["github: Codex, starts npx", "my docs. new: Codex, at mcp.example.com, off", "other: Codex, starts run.exe"],
            ForAll());
        Assert.Equal(["config.toml: Codex, can't be read: line 3"], In("me/shop"));
        Assert.Empty(In("me/shop", isStart: false));
        Assert.Equal([@"C:\code\shop"], CodexSettings.From(File.ReadAllText(_pc.PathOf("me/.codex/config.toml"))).Folders);
    }

    [Theory]
    [InlineData("")]
    [InlineData("mcp_servers = 5")]
    [InlineData("mcp_servers = [1, 1979-05-27, nan]")]
    [InlineData("[[mcp_servers]]\ncommand = 'npx'")]
    public void Finds_no_servers_in_other_toml(string text)
    {
        _pc.Write("me/.codex/config.toml", text);

        Assert.Empty(ForAll());
    }

    [Fact]
    public void Notices_a_change_and_a_file_that_is_too_large()
    {
        State("""{"mcpServers": {"a": {}}}""");
        Assert.Equal(["a: Claude Code"], ForAll());

        State("""{"mcpServers": {"other": {}}}""");
        Assert.Equal(["other: Claude Code"], ForAll());

        State(new string(' ', 5 * 1024 * 1024) + "{}");
        Assert.Equal([".claude.json: Claude Code, too large to read"], ForAll());

        File.Delete(_pc.PathOf("me/.claude.json"));
        Assert.Empty(ForAll());
    }

    [Fact]
    public void Says_so_when_a_file_is_locked()
    {
        using var file = new FileStream(_pc.Write("me/.claude.json", "{}"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Equal([".claude.json: Claude Code, can't be read"], ForAll());
    }

    private void State(string text) =>
        _pc.Write("me/.claude.json", text.Replace("SHOP", _pc.PathOf("me/shop").Replace('\\', '/'), StringComparison.Ordinal));

    private string[] ForAll() => [.. McpServers.ForAll(_pc.Homes, _files).Select(Text)];

    private string[] In(string folder, bool isStart = true) => [.. McpServers.In(_pc.Place(folder, isStart), _pc.Homes, _files).Select(Text)];

    private static string Text(AgentItem item) =>
        $"{item.Name}: {string.Join(", ", [.. item.Agents, .. new[] { item.About, item.IsOff ? "off" : null }.OfType<string>()])}";
}
