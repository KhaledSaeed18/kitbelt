using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Hashes;

namespace Kitbelt.Tools.Agents;

/// <summary>Shows what the AI agents read and use in each project, and where it is written. It never changes any of it.</summary>
public static class AgentFilesTool
{
    // They remember what they have read. The page and a command may ask at the same time.
    private static readonly Lock OneAtATime = new();
    private static readonly SettingsFiles Files = new();

    public static ListTool Tool { get; } = new()
    {
        Id = "agent-files",
        Name = "Agent files",
        Description = "What your agents read and use in each project",
        Group = ToolGroups.Agents,
        Icon = "\uE8F1",
        OtherWords = ["claude.md", "agents.md", "mcp", "skills", "hooks", "agent instructions"],
        SearchHint = "Search by name, project or kind, such as mcp",
        Read = _ =>
        {
            lock (OneAtATime)
            {
                return List(AgentHomes.Find(), ProjectFolders.Known(), Files);
            }
        },
        NothingFound = typed => typed.Length == 0
            ? "No agent files found. Kitbelt looks for CLAUDE.md, AGENTS.md, MCP servers, skills and hooks in your projects and your user folder."
            : $"Nothing found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(AgentHomes homes, IReadOnlyList<FoundProject> projects, SettingsFiles files)
    {
        AgentItem[] all =
        [
            .. InstructionFiles.ForAll(homes),
            .. McpServers.ForAll(homes, files),
            .. PluginFiles.ForAll(homes, files),
            .. SkillFiles.ForAll(homes, files),
            .. HookFiles.ForAll(homes, files),
        ];

        // The user's folder can be a place to start as well, and the files for all projects are in it.
        var shown = all.Select(item => item.Path).Where(path => path != homes.ClaudeState).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. AgentPlaces.Find(homes.User, projects, Used(homes, files))
                .Select(place => Section(place.Folder, Path.GetFileName(place.Folder), place.Folder,
                [
                    .. InstructionFiles.In(place, homes),
                    .. McpServers.In(place, homes, files),
                    .. PluginFiles.In(place, homes, files),
                    .. SkillFiles.In(place, files),
                    .. HookFiles.In(place, homes, files),
                ], shown))
                .Prepend(Section("all", "All projects", null, all, []))
                .Where(section => section.Rows.Count > 0),
        ];
    }

    /// <summary>Folders that the agents know. Not all of them have Git.</summary>
    private static IEnumerable<string> Used(AgentHomes homes, SettingsFiles files) =>
    [
        .. files.Read(homes.ClaudeState, ClaudeState.From)?.Value?.Projects.Keys ?? [],
        .. files.Read(Path.Combine(homes.Codex, CodexSettings.FileName), CodexSettings.From)?.Value?.Folders ?? [],
        .. PluginFiles.Projects(homes, files),
    ];

    private static ListSection Section(string id, string name, string? note, IEnumerable<AgentItem> items, HashSet<string> shownBefore) =>
        new(id, name,
        [
            .. items
                .Where(item => !shownBefore.Contains(item.Path))
                .OrderBy(item => item.Kind)
                // Two hooks can look the same, but each row needs an id of its own.
                .GroupBy(item => (item.Kind, item.Path, item.Name))
                .SelectMany(same => same.Select((item, number) => ToRow($"{id} {item.Kind} {item.Path} {item.Name} {number}", item))),
        ])
        {
            Note = note,
        };

    private static ListRow ToRow(string id, AgentItem item)
    {
        var folder = item.IsFolder ? item.Path : Path.GetDirectoryName(item.Path)!;
        var openFolder = OpenAction.ForFolder("Open folder", folder);
        var copy = new CopyAction("Copy its path", item.Path);

        return new ListRow(id, item.Name)
        {
            Mark = item.Kind switch
            {
                AgentItemKind.Server => "MCP server",
                _ => item.Kind.ToString(),
            },
            Detail = string.Join(": ", new[] { string.Join(", ", item.Agents), item.About }.Where(text => !string.IsNullOrEmpty(text))),
            Value = item.IsOff ? "off" : item.Size is { } size ? HashTool.Size(size) : null,
            Main = item.IsFolder ? openFolder : new OpenAction("Open file", item.Path),
            More = item.IsFolder ? [copy] : [openFolder, copy],
        };
    }
}
