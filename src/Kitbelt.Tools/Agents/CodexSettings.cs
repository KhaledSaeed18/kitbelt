namespace Kitbelt.Tools.Agents;

/// <summary>What is of interest in config.toml of Codex.</summary>
/// <param name="HooksOn">Null when the file doesn't say.</param>
/// <param name="Folders">Where the user said whether Codex can trust the folder, so it was used there.</param>
internal sealed record CodexSettings(IReadOnlyList<McpServer> Servers, IReadOnlyList<AgentHook> Hooks, bool? HooksOn, IReadOnlyList<string> Folders)
{
    public const string FileName = "config.toml";

    public static CodexSettings From(string text)
    {
        var file = TomlSettings.Read(text);
        var features = file.ValueOf("features");

        return new(
            McpServer.In(file.ValueOf("mcp_servers"), server => server.YesOrNo("enabled") == false),
            AgentHook.In(file.ValueOf("hooks")),
            // The second one is its older name.
            features.YesOrNo("hooks") ?? features.YesOrNo("codex_hooks"),
            [.. file.ValueOf("projects").Entries().Select(project => project.Name)]);
    }
}
