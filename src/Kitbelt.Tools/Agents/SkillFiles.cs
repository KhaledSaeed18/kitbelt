using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using static Kitbelt.Tools.Agents.AgentNames;

namespace Kitbelt.Tools.Agents;

/// <summary>What a skill says about itself at the start of its file.</summary>
internal sealed record SkillStart(string? Name, string? Description)
{
    private const string Line = "---";

    // No agent needs more, and a file with thousands would hold up the list.
    private const int MostNested = 32;

    public static SkillStart From(string text)
    {
        using var lines = new StringReader(text);

        if (lines.ReadLine()?.TrimEnd() != Line)
        {
            return new(null, null);
        }

        var start = new List<string>();

        while (lines.ReadLine() is { } line && line.TrimEnd() != Line)
        {
            start.Add(line);
        }

        return new(Read(start, "name"), Read(start, "description"));
    }

    private static string? Read(List<string> lines, string name)
    {
        var found = FromYaml(string.Join('\n', lines), name) ?? FromLine(lines, name);

        return string.IsNullOrWhiteSpace(found) ? null : AgentFiles.Short(found);
    }

    private static string? FromYaml(string yaml, string name)
    {
        try
        {
            var parser = new Parser(new StringReader(yaml));
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();

            if (!parser.TryConsume<MappingStart>(out _))
            {
                return null;
            }

            while (parser.TryConsume<Scalar>(out var key))
            {
                if (key.Value == name)
                {
                    return parser.TryConsume<Scalar>(out var value) ? value.Value : null;
                }

                if (!TrySkip(parser))
                {
                    return null;
                }
            }
        }
        catch (Exception problem) when (problem is YamlException or ArgumentException or InvalidOperationException or FormatException)
        {
            // Agents forgive more than YAML does, such as a description with a : in it.
        }

        return null;
    }

    /// <summary>Goes past a value with everything in it. Returns false when it is nested too deep.</summary>
    private static bool TrySkip(Parser parser)
    {
        var depth = 0;

        do
        {
            depth += parser.Consume<ParsingEvent>().NestingIncrease;
        }
        while (depth is > 0 and <= MostNested);

        return depth == 0;
    }

    private static string? FromLine(List<string> lines, string name) =>
        lines.FirstOrDefault(line => line.StartsWith(name + ":", StringComparison.Ordinal))?[(name.Length + 1)..].Trim().Trim('"', '\'');
}

/// <summary>Finds the skills of the agents, and the commands of Claude Code, which are skills by now.</summary>
internal static class SkillFiles
{
    private const string FileName = "SKILL.md";

    // Skills that Claude Code gets from claude.ai. Nobody edits them here.
    private const string Synced = "synced";

    // OpenCode looks no deeper either.
    private const int MaxDepth = 6;

    // One that can't be opened must not hide all others.
    private static readonly EnumerationOptions WhatCanBeRead = new() { IgnoreInaccessible = true, AttributesToSkip = 0 };

    public static IEnumerable<AgentItem> ForAll(AgentHomes homes, SettingsFiles files)
    {
        var claude = Path.Combine(homes.Claude, "skills");
        var usualClaude = Path.Combine(homes.User, ".claude", "skills");
        var isUsual = claude.Equals(usualClaude, StringComparison.OrdinalIgnoreCase);

        return
        [
            .. Items(claude, files, isUsual ? [Claude, OpenCode] : [Claude]),
            .. isUsual ? [] : Items(usualClaude, files, OpenCode),
            .. Commands(homes.Claude, "commands", files),
            .. Items(Path.Combine(homes.User, ".agents", "skills"), files, Codex, OpenCode),
            // Where the skill installer of Codex puts them. Those that come with Codex are in a hidden folder.
            .. Items(Path.Combine(homes.Codex, "skills"), files, Codex),
            .. OfOpenCode(homes.OpenCode, files),
        ];
    }

    /// <summary>OpenCode looks in all folders above, and the others only where they are started.</summary>
    public static IEnumerable<AgentItem> In(AgentPlace place, SettingsFiles files) =>
    [
        .. Items(Path.Combine(place.Folder, ".claude", "skills"), files, place.IsStart ? [Claude, OpenCode] : [OpenCode]),
        .. place.IsStart ? Commands(place.Folder, @".claude\commands", files) : [],
        .. Items(Path.Combine(place.Folder, ".agents", "skills"), files, place.IsStart ? [Codex, OpenCode] : [OpenCode]),
        .. OfOpenCode(Path.Combine(place.Folder, ".opencode"), files),
    ];

    /// <summary>How many skills are in the folders of this one, such as those of a plugin.</summary>
    public static int CountIn(string folder) => FilesIn(folder).Count();

    private static IEnumerable<AgentItem> Items(string folder, SettingsFiles files, params string[] agents) =>
        FilesIn(folder).Select(path => Item(path, Path.GetFileName(Path.GetDirectoryName(path)!), files, agents));

    /// <summary>A command is named after its file and the folders it is in, such as web:deploy.</summary>
    private static IEnumerable<AgentItem> Commands(string folder, string inside, SettingsFiles files) =>
        InstructionFiles.MarkdownIn(folder, inside).Select(file =>
            Item(file.Path, null, files, [Claude]) with
            {
                Name = Path.ChangeExtension(Path.GetRelativePath(Path.Combine(folder, inside), file.Path), null).Replace('\\', ':'),
            });

    /// <summary>OpenCode also reads single files, and skills in folders that only group them.</summary>
    private static IEnumerable<AgentItem> OfOpenCode(string folder, SettingsFiles files)
    {
        var root = Path.Combine(folder, "skills");

        return Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.md", WhatCanBeRead)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(path => Item(path, Path.GetFileNameWithoutExtension(path), files, [OpenCode]))
                .Concat(Below(root, MaxDepth))
            : [];

        IEnumerable<AgentItem> Below(string place, int depth) =>
            depth == 0 ? [] : FoldersIn(place).SelectMany(inside => FileIn(inside) is { } path
                ? [Item(path, Path.GetFileName(inside), files, [OpenCode])]
                : Below(inside, depth - 1));
    }

    private static AgentItem Item(string path, string? folderName, SettingsFiles files, string[] agents)
    {
        var start = files.Read(path, SkillStart.From);

        return new(AgentItemKind.Skill, start?.Value?.Name ?? folderName ?? "", path)
        {
            Agents = agents,
            About = start?.Problem ?? start?.Value?.Description,
            Size = InstructionFiles.SizeOf(path),
        };
    }

    private static IEnumerable<string> FilesIn(string folder) => FoldersIn(folder).Select(FileIn).OfType<string>();

    private static string? FileIn(string folder) => Path.Combine(folder, FileName) is var path && File.Exists(path) ? path : null;

    /// <summary>Skills are often links to one place for all agents. One to another PC could keep the list waiting.</summary>
    private static IEnumerable<string> FoldersIn(string folder) =>
        Directory.Exists(folder)
            ? new DirectoryInfo(folder)
                .EnumerateDirectories("*", WhatCanBeRead)
                .Where(inside => inside.Name[0] != '.'
                    && !inside.Name.Equals(Synced, StringComparison.OrdinalIgnoreCase)
                    && inside.Name != "node_modules"
                    && (inside.LinkTarget is not { } target || AgentPlaces.IsOnThisPc(Path.GetFullPath(target, folder))))
                .Select(inside => inside.FullName)
                .Order(StringComparer.OrdinalIgnoreCase)
            : [];
}
