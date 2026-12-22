using System.Text.Json;
using static Kitbelt.Tools.Agents.AgentNames;

namespace Kitbelt.Tools.Agents;

/// <param name="Name">When it runs, such as "PreToolUse, Bash".</param>
/// <param name="About">What it starts or asks, without its arguments.</param>
internal sealed record AgentHook(string Name, string? About)
{
    /// <summary>The hooks in an object, by the event they run at. Claude Code and Codex write them the same way.</summary>
    public static IReadOnlyList<AgentHook> In(JsonElement hooks) =>
    [
        .. from one in hooks.Entries()
           from matching in one.Value.Items()
           let tools = matching.TextOf("matcher") is { } matcher ? WithoutSecrets.Matcher(matcher) : null
           from hook in matching.ValueOf("hooks").Items()
           where hook.ValueKind == JsonValueKind.Object
           select new AgentHook(tools is null ? one.Name : $"{one.Name}, {tools}", AboutOf(hook)),
    ];

    private static string? AboutOf(JsonElement hook)
    {
        // Codex can have another command for Windows.
        var command = hook.TextOf("commandWindows") ?? hook.TextOf("command_windows") ?? hook.TextOf("command");

        return hook.TextOf("type") switch
        {
            "http" => hook.TextOf("url") is { } url ? WithoutSecrets.Address(url) : null,
            "mcp_tool" => hook.TextOf("server") is { } server ? $"asks the server {AgentFiles.Short(server)}" : null,
            "prompt" or "agent" => "asks a model",
            _ => command is null ? null : WithoutSecrets.Program(command),
        };
    }
}

/// <summary>Finds the hooks of Claude Code and Codex. OpenCode has none.</summary>
internal static class HookFiles
{
    public static IEnumerable<AgentItem> ForAll(AgentHomes homes, SettingsFiles files)
    {
        var claude = ClaudeSettings.ForAll(homes, files);

        return
        [
            .. Items(claude.Path, Claude, claude.Value?.Hooks, claude.Problem, claude.Value?.HooksOff == true),
            .. OfCodex(homes.Codex, files, null),
        ];
    }

    /// <summary>Of a folder that is only above, neither reads the hooks.</summary>
    public static IEnumerable<AgentItem> In(AgentPlace place, AgentHomes homes, SettingsFiles files)
    {
        if (!place.IsStart)
        {
            return [];
        }

        ClaudeSettingsFile[] claude = [.. ClaudeSettings.For(place, homes, files)];
        var isOff = claude.Select(file => file.Value?.HooksOff).FirstOrDefault(off => off is not null) == true;

        return
        [
            // The last one is for all projects and is shown there. What is shared comes before what is only here.
            .. claude[..^1].Reverse().SelectMany(file => Items(file.Path, Claude, file.Value?.Hooks, file.Problem, isOff)),
            .. OfCodex(Path.Combine(place.Folder, ".codex"), files, homes.Codex),
        ];
    }

    /// <param name="general">The folder of the settings for all projects, or null when this is the one.</param>
    private static IEnumerable<AgentItem> OfCodex(string folder, SettingsFiles files, string? general)
    {
        var path = Path.Combine(folder, "hooks.json");
        var own = files.Read(path, text => new HookFile(AgentHook.In(SettingsFiles.Json(text).ValueOf("hooks"))));
        var settings = Settings(folder);
        var isOff = (settings?.Value?.HooksOn ?? (general is null ? null : Settings(general)?.Value?.HooksOn)) == false;

        // A mistake in config.toml is shown once, with the servers.
        return
        [
            .. Items(path, Codex, own?.Value?.Hooks, own?.Problem, isOff),
            .. Items(Path.Combine(folder, CodexSettings.FileName), Codex, settings?.Value?.Hooks, null, isOff),
        ];

        SettingsFile<CodexSettings>? Settings(string place) => files.Read(Path.Combine(place, CodexSettings.FileName), CodexSettings.From);
    }

    private static IEnumerable<AgentItem> Items(string path, string agent, IEnumerable<AgentHook>? hooks, string? problem, bool isOff) =>
        problem is not null
            ? [new AgentItem(AgentItemKind.Hook, Path.GetFileName(path), path) { Agents = [agent], About = problem }]
            : (hooks ?? []).Select(hook => new AgentItem(AgentItemKind.Hook, AgentFiles.Short(hook.Name), path)
            {
                Agents = [agent],
                About = hook.About,
                IsOff = isOff,
            });

    private sealed record HookFile(IReadOnlyList<AgentHook> Hooks);
}
