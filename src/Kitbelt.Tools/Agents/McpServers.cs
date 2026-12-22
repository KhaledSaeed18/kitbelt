using System.Text.Json;
using static Kitbelt.Tools.Agents.AgentNames;

namespace Kitbelt.Tools.Agents;

/// <param name="About">What it starts or where it is, without its arguments and the rest of its address.</param>
internal sealed record McpServer(string Name, string? About, bool IsOff)
{
    /// <summary>The servers in an object, by their names.</summary>
    /// <param name="isOff">For agents that switch a server off right there.</param>
    public static IReadOnlyList<McpServer> In(JsonElement servers, Func<JsonElement, bool>? isOff = null) =>
    [
        .. servers.Entries()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.Object)
            .Select(entry => new McpServer(entry.Name, AboutOf(entry.Value), isOff?.Invoke(entry.Value) == true)),
    ];

    /// <summary>OpenCode writes the program and its arguments as one list.</summary>
    private static string? AboutOf(JsonElement server) =>
        (server.TextOf("command") ?? server.ValueOf("command").Items().FirstOrDefault().Text()) is { } command
            ? WithoutSecrets.Program(command)
            : server.TextOf("url") is { } url ? WithoutSecrets.Address(url) : null;
}

/// <summary>What is of interest in ~/.claude.json, where Claude Code keeps much more.</summary>
/// <param name="Servers">Those for all projects.</param>
internal sealed record ClaudeState(IReadOnlyList<McpServer> Servers, IReadOnlyDictionary<string, ClaudeProject> Projects)
{
    public static ClaudeState From(string text)
    {
        var file = SettingsFiles.Json(text);
        var projects = new Dictionary<string, ClaudeProject>(StringComparer.OrdinalIgnoreCase);

        foreach (var (path, project) in file.ValueOf("projects").Entries())
        {
            if (AgentFiles.Folder(path) is { } folder)
            {
                projects[folder] = new(
                    McpServer.In(project.ValueOf("mcpServers")),
                    project.TextsOf("disabledMcpServers"),
                    project.TextsOf("disabledMcpjsonServers"));
            }
        }

        return new(McpServer.In(file.ValueOf("mcpServers")), projects);
    }
}

/// <param name="Off">Servers that are switched off, of those that were added with a command.</param>
/// <param name="OffInFile">The same for those in .mcp.json.</param>
internal sealed record ClaudeProject(IReadOnlyList<McpServer> Servers, IReadOnlySet<string> Off, IReadOnlySet<string> OffInFile);

/// <summary>Finds the MCP servers of the agents.</summary>
internal static class McpServers
{
    public static IEnumerable<AgentItem> ForAll(AgentHomes homes, SettingsFiles files)
    {
        var claude = files.Read(homes.ClaudeState, ClaudeState.From);

        return Items(homes.ClaudeState, Claude, claude?.Value?.Servers, claude?.Problem);
    }

    public static IEnumerable<AgentItem> In(AgentPlace place, AgentHomes homes, SettingsFiles files)
    {
        if (!place.IsStart)
        {
            return [];
        }

        var project = files.Read(homes.ClaudeState, ClaudeState.From)?.Value?.Projects.GetValueOrDefault(place.Folder);
        var shared = Path.Combine(place.Folder, ".mcp.json");
        var servers = files.Read(shared, text => new Holder(McpServer.In(SettingsFiles.Json(text).ValueOf("mcpServers"))));

        return
        [
            .. Items(homes.ClaudeState, Claude, SwitchOff(project?.Servers, project?.Off), null),
            .. Items(shared, Claude, SwitchOff(servers?.Value?.Servers, project?.OffInFile), servers?.Problem),
        ];
    }

    private static IEnumerable<McpServer>? SwitchOff(IEnumerable<McpServer>? servers, IReadOnlySet<string>? off) =>
        servers?.Select(server => off?.Contains(server.Name) == true ? server with { IsOff = true } : server);

    private static IEnumerable<AgentItem> Items(string path, string agent, IEnumerable<McpServer>? servers, string? problem) =>
        problem is not null
            ? [new AgentItem(AgentItemKind.Server, Path.GetFileName(path), path) { Agents = [agent], About = problem }]
            : (servers ?? []).Select(server => new AgentItem(AgentItemKind.Server, AgentFiles.Short(server.Name), path)
            {
                Agents = [agent],
                About = server.About,
                IsOff = server.IsOff,
            });

    private sealed record Holder(IReadOnlyList<McpServer> Servers);
}
