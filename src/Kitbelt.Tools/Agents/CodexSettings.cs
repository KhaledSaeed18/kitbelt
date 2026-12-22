namespace Kitbelt.Tools.Agents;

/// <summary>What is of interest in config.toml of Codex.</summary>
/// <param name="Folders">Where the user said whether Codex can trust the folder, so it was used there.</param>
internal sealed record CodexSettings(IReadOnlyList<McpServer> Servers, IReadOnlyList<string> Folders)
{
    public const string FileName = "config.toml";

    public static CodexSettings From(string text)
    {
        var file = TomlSettings.Read(text);

        return new(
            McpServer.In(file.ValueOf("mcp_servers"), server => server.YesOrNo("enabled") == false),
            [.. file.ValueOf("projects").Entries().Select(project => project.Name)]);
    }
}
