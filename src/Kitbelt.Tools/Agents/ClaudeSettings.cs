namespace Kitbelt.Tools.Agents;

/// <summary>What is of interest in settings.json of Claude Code.</summary>
/// <param name="HooksOff">Null when the file doesn't say.</param>
/// <param name="OffServers">Servers of .mcp.json that are switched off.</param>
/// <param name="Plugins">Whether each plugin is on, by its name and where it is from.</param>
internal sealed record ClaudeSettings(
    IReadOnlyList<AgentHook> Hooks, bool? HooksOff, IReadOnlySet<string> OffServers, IReadOnlyDictionary<string, bool> Plugins)
{
    private const string FileName = "settings.json";

    public static ClaudeSettings From(string text)
    {
        var file = SettingsFiles.Json(text);
        var plugins = file.ValueOf("enabledPlugins");

        return new(
            AgentHook.In(file.ValueOf("hooks")),
            file.YesOrNo("disableAllHooks"),
            file.TextsOf("disabledMcpjsonServers"),
            plugins.Entries()
                .Where(plugin => plugins.YesOrNo(plugin.Name) is not null)
                .DistinctBy(plugin => plugin.Name)
                .ToDictionary(plugin => plugin.Name, plugin => plugins.YesOrNo(plugin.Name) == true));
    }

    /// <summary>The settings for all projects.</summary>
    public static ClaudeSettingsFile ForAll(AgentHomes homes, SettingsFiles files) => Read(Path.Combine(homes.Claude, FileName), files);

    /// <summary>The settings that count in a project. What the first one says goes before the others.</summary>
    public static IEnumerable<ClaudeSettingsFile> For(AgentPlace place, AgentHomes homes, SettingsFiles files) =>
    [
        Read(Path.Combine(place.Folder, ".claude", "settings.local.json"), files),
        Read(Path.Combine(place.Folder, ".claude", FileName), files),
        ForAll(homes, files),
    ];

    private static ClaudeSettingsFile Read(string path, SettingsFiles files)
    {
        var file = files.Read(path, From);
        return new(path, file?.Value, file?.Problem);
    }
}

/// <param name="Value">Null when there is no such file or it can't be read.</param>
internal sealed record ClaudeSettingsFile(string Path, ClaudeSettings? Value, string? Problem);
