using System.Reflection;
using System.Text.Json;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

/// <summary>
/// Every field of every format gets a marker, and none of them may come out anywhere. A new format adds its files
/// here first.
/// </summary>
public sealed class AgentSecretsTests : IDisposable
{
    private const string Secret = "SECRET-1";

    private const string JsonServers = """
        {
          "local": {"type": "stdio", "command": "npx", "args": ["-y", "SECRET-1", "--key=SECRET-1"], "env": {"SECRET-1": "SECRET-1"}, "cwd": "SECRET-1"},
          "whole": {"command": "npx --key SECRET-1 SECRET-1", "SECRET-1": "SECRET-1"},
          "before": {"command": "KEY=SECRET-1 npx"},
          "remote": {"type": "http", "url": "https://SECRET-1:SECRET-1@mcp.example.com:8443/SECRET-1?key=SECRET-1#SECRET-1",
                     "headers": {"Authorization": "Bearer SECRET-1"}, "headersHelper": "echo SECRET-1",
                     "oauth": {"clientId": "SECRET-1", "clientSecret": "SECRET-1"}},
          "odd": {"type": "SECRET-1", "command": ["SECRET-1=SECRET-1"], "url": "SECRET-1"},
          "wrong": {"command": {"SECRET-1": "SECRET-1"}, "url": ["SECRET-1"], "env": "SECRET-1", "args": "SECRET-1"}
        }
        """;

    private const string CodexConfig = """
        notify = ["SECRET-1"]
        [mcp_servers.local]
        command = "npx"
        args = ["-y", "SECRET-1", "--key=SECRET-1"]
        env = { KEY = "SECRET-1" }
        env_vars = ["SECRET-1", { name = "SECRET-1", source = "remote" }]
        [mcp_servers.whole]
        command = "npx --key SECRET-1"
        [mcp_servers.remote]
        url = "https://SECRET-1:SECRET-1@mcp.example.com/SECRET-1"
        bearer_token_env_var = "SECRET-1"
        http_headers = { "Authorization" = "SECRET-1" }
        env_http_headers = { "Authorization" = "SECRET-1" }
        http_headers_helper = "echo SECRET-1"
        [mcp_servers.remote.oauth]
        client_secret = "SECRET-1"
        [[hooks.PreToolUse]]
        matcher = "Bash"
        [[hooks.PreToolUse.hooks]]
        type = "command"
        command = "python check.py --key SECRET-1"
        command_windows = "KEY=SECRET-1 python"
        statusMessage = "SECRET-1"
        [hooks.state.SECRET-1]
        trusted_hash = "SECRET-1"
        """;

    // The remembered files are in a tuple, which has fields.
    private static readonly JsonSerializerOptions WithFields = new() { IncludeFields = true };

    private const string Hooks = """
        {
          "PreToolUse": [
            {"matcher": "Bash", "SECRET-1": "SECRET-1", "hooks": [
              {"type": "command", "command": "python check.py --key SECRET-1", "statusMessage": "SECRET-1", "if": "Bash(SECRET-1)"},
              {"type": "command", "command": "KEY=SECRET-1 ./check.sh"},
              {"type": "command", "command": "node", "args": ["SECRET-1"], "commandWindows": "KEY=SECRET-1 node", "command_windows": "node SECRET-1"},
              {"type": "http", "url": "https://SECRET-1@hooks.example.com/SECRET-1", "headers": {"Authorization": "SECRET-1"}},
              {"type": "prompt", "prompt": "SECRET-1", "model": "SECRET-1"},
              {"type": "mcp_tool", "server": "scanner", "tool": "SECRET-1", "input": {"key": "SECRET-1"}},
              {"type": "SECRET-1", "command": ["SECRET-1"]}
            ]},
            {"matcher": "Bash(curl -H SECRET-1)", "hooks": [{"command": "npx"}]},
            "SECRET-1"
          ],
          "Stop": "SECRET-1"
        }
        """;

    private const string OpenCodeServers = """
          "local": {"type": "local", "command": ["npx", "-y", "SECRET-1", "--key=SECRET-1"], "environment": {"KEY": "SECRET-1"}, "cwd": "SECRET-1"},
          "whole": {"type": "local", "command": ["npx --key SECRET-1", "SECRET-1"]},
          "remote": {"type": "remote", "url": "https://SECRET-1@mcp.example.com/SECRET-1", "headers": {"Authorization": "SECRET-1"},
                     "oauth": {"client_id": "SECRET-1", "client_secret": "SECRET-1"}, "protocol": "SECRET-1"},
        """;

    private readonly AgentFolder _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Nothing_gives_away_a_secret()
    {
        WriteAll();

        AssertNoSecrets(expectedServers: 33, expectedHooks: 42);
    }

    [Fact]
    public void Nothing_gives_away_a_secret_when_a_file_is_broken()
    {
        var files = WriteAll();
        var random = new Random(20261222);

        for (var round = 0; round < 60; round++)
        {
            foreach (var (path, text) in files)
            {
                // Cut off, or with a wrong sign somewhere.
                var at = random.Next(text.Length);
                File.WriteAllText(path, round % 2 == 0 ? text[..at] : text[..at] + "\"}]=,:"[random.Next(6)] + text[(at + 1)..]);
            }

            AssertNoSecrets(expectedServers: 0, expectedHooks: 0);
        }
    }

    private Dictionary<string, string> WriteAll()
    {
        var shop = _pc.PathOf("me/shop").Replace('\\', '/');

        return new (string Name, string Text)[]
        {
            ("me/.claude.json", $$"""
                {"oauthAccount": "SECRET-1", "mcpServers": {{JsonServers}},
                 "projects": {"{{shop}}": {"history": ["SECRET-1"], "mcpServers": {{JsonServers}} } } }
                """),
            ("me/shop/.mcp.json", $$"""{"mcpServers": {{JsonServers}} }"""),
            ("me/.config/opencode/opencode.jsonc", $$"""{"provider": "SECRET-1", /* SECRET-1 */ "mcp": {"servers": { {{OpenCodeServers}} } } }"""),
            ("me/shop/opencode.json", $$"""{"mcp": { {{OpenCodeServers}} } }"""),
            ("me/shop/.opencode/opencode.json", $$"""{"mcp": {"servers": { {{OpenCodeServers}} } } }"""),
            ("me/.codex/config.toml", CodexConfig),
            ("me/shop/.codex/config.toml", CodexConfig),
            ("me/.codex/hooks.json", $$"""{"description": "SECRET-1", "hooks": {{Hooks}} }"""),
            ("me/shop/.codex/hooks.json", $$"""{"hooks": {{Hooks}} }"""),
            ("me/.claude/settings.json", $$"""{"env": {"KEY": "SECRET-1"}, "apiKeyHelper": "SECRET-1", "hooks": {{Hooks}} }"""),
            ("me/shop/.claude/settings.json", $$"""{"env": {"KEY": "SECRET-1"}, "hooks": {{Hooks}} }"""),
            ("me/shop/.claude/settings.local.json", $$"""{"hooks": {{Hooks}} }"""),
        }.ToDictionary(file => _pc.Write(file.Name, file.Text), file => file.Text);
    }

    private void AssertNoSecrets(int expectedServers, int expectedHooks)
    {
        var files = new SettingsFiles();
        var sections = AgentFilesTool.List(_pc.Homes, [], files);
        var rows = sections.SelectMany(section => section.Rows).ToArray();
        var texts = sections.SelectMany(section => new[] { section.Id, section.Name, section.Note })
            .Concat(rows.SelectMany(row => new[] { row.ToString(), row.Main?.ToString() }.Concat(row.More.Select(action => action.ToString()))));

        // Everything that a row, its menu and the command can show, copy or open is in these.
        Assert.All(texts, text => Assert.DoesNotContain(Secret, text ?? "", StringComparison.OrdinalIgnoreCase));
        Assert.True(rows.Count(row => row.Mark == "MCP server") >= expectedServers);
        Assert.True(rows.Count(row => row.Mark == "Hook") >= expectedHooks);
        AssertNotRemembered(files);
    }

    /// <summary>What stays in memory would show up in a report of a crash.</summary>
    private static void AssertNotRemembered(SettingsFiles files)
    {
        var known = (System.Collections.IDictionary)typeof(SettingsFiles)
            .GetField("_known", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(files)!;

        Assert.NotEmpty(known);
        Assert.All(known.Values.Cast<object>(), file => Assert.DoesNotContain(Secret, JsonSerializer.Serialize(file, WithFields), StringComparison.OrdinalIgnoreCase));
    }
}
