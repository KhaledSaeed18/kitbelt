using static Kitbelt.Tools.Agents.AgentNames;

namespace Kitbelt.Tools.Agents;

/// <summary>Finds CLAUDE.md, AGENTS.md and the like, and tells which agent reads which one.</summary>
internal static class InstructionFiles
{
    private const string ClaudeFile = "CLAUDE.md";
    private const string AgentsFile = "AGENTS.md";
    private const string OverrideFile = "AGENTS.override.md";

    private static readonly string[] ClaudeFiles = [ClaudeFile, @".claude\CLAUDE.md", "CLAUDE.local.md"];

    private static readonly EnumerationOptions AllBelow = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 8,
        // A link can lead back to where it is.
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true,
    };

    /// <summary>Those that count for all projects.</summary>
    public static IEnumerable<AgentItem> ForAll(AgentHomes homes)
    {
        var openCode = Path.Combine(homes.OpenCode, AgentsFile);
        var claude = Path.Combine(homes.Claude, ClaudeFile);
        var usualClaude = Path.Combine(homes.User, ".claude", ClaudeFile);
        var openCodeReadsClaude = SizeOf(openCode) is null;

        IEnumerable<AgentItem?> items =
        [
            Item(claude, ClaudeFile, Claude, When(openCodeReadsClaude && IsSame(claude, usualClaude), OpenCode)),
            IsSame(claude, usualClaude) || !openCodeReadsClaude ? null : Item(usualClaude, ClaudeFile, OpenCode),
            .. MarkdownIn(homes.Claude, "rules").Select(file => Item(file.Path, file.Name, Claude)),
            .. ForCodex(homes.Codex),
            Item(openCode, AgentsFile, OpenCode),
        ];

        return items.OfType<AgentItem>();
    }

    public static IEnumerable<AgentItem> In(AgentPlace place, AgentHomes homes)
    {
        var folder = place.Folder;
        var isOverridden = SizeOf(Path.Combine(folder, OverrideFile)) > 0;
        var hasAgents = SizeOf(Path.Combine(folder, AgentsFile));
        var openCodeReads = place.IsStart || IsBelow(folder, homes.User);
        var otherAgents = Path.Combine(folder, ".claude", AgentsFile);
        // Looking in all folders above takes a while, so it is done only where it matters.
        var claudeReadsAgents = (hasAgents is not null || SizeOf(otherAgents) is not null) && !HasClaudeFile(folder, homes);

        IEnumerable<AgentItem?> items =
        [
            Item(Path.Combine(folder, ClaudeFile), ClaudeFile, Claude, When(openCodeReads && hasAgents is null, OpenCode)),
            .. ClaudeFiles[1..].Select(name => Item(Path.Combine(folder, name), name, Claude)),
            Item(Path.Combine(folder, OverrideFile), OverrideFile, When(place.IsStart && isOverridden, Codex)),
            Item(
                Path.Combine(folder, AgentsFile),
                AgentsFile,
                When(claudeReadsAgents, Claude),
                When(place.IsStart && hasAgents > 0 && !isOverridden, Codex),
                When(openCodeReads, OpenCode)),
            Item(otherAgents, @".claude\AGENTS.md", When(claudeReadsAgents, Claude)),
            .. MarkdownIn(folder, @".claude\rules").Select(file => Item(file.Path, file.Name, Claude)),
        ];

        // One that nobody reads is no agent file here.
        return items.OfType<AgentItem>().Where(item => item.Agents.Count > 0);
    }

    /// <summary>All .md files in a folder and below, with their names seen from the folder above.</summary>
    public static IEnumerable<(string Path, string Name)> MarkdownIn(string folder, string inside)
    {
        var root = Path.Combine(folder, inside);

        return Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.md", AllBelow)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(path => (path, Path.GetRelativePath(folder, path)))
            : [];
    }

    public static long? SizeOf(string path) => new FileInfo(path) is { Exists: true } file ? file.Length : null;

    /// <summary>Codex takes the first of the two that isn't empty.</summary>
    private static IEnumerable<AgentItem?> ForCodex(string folder)
    {
        var first = Path.Combine(folder, OverrideFile);
        var other = Path.Combine(folder, AgentsFile);

        if (SizeOf(first) > 0)
        {
            yield return Item(first, OverrideFile, Codex);
            yield return Item(other, AgentsFile) is { } unused ? unused with { About = $"not read, because {OverrideFile} is there" } : null;
        }
        else
        {
            yield return Item(other, AgentsFile, Codex);
        }
    }

    /// <summary>With one of its own here or above, Claude Code doesn't read AGENTS.md. The one for all projects doesn't count.</summary>
    private static bool HasClaudeFile(string? folder, AgentHomes homes)
    {
        for (; folder is not null && Path.GetDirectoryName(folder) is not null; folder = Path.GetDirectoryName(folder))
        {
            var here = folder;

            if (ClaudeFiles.Select(name => Path.Combine(here, name)).Any(path =>
                SizeOf(path) is not null && !IsSame(path, Path.Combine(homes.Claude, ClaudeFile))))
            {
                return true;
            }
        }

        return false;
    }

    private static AgentItem? Item(string path, string name, params IEnumerable<string?> agents) =>
        SizeOf(path) is { } size
            ? new(AgentItemKind.Instructions, name, path) { Agents = [.. agents.OfType<string>()], Size = size }
            : null;

    private static string? When(bool reads, string agent) => reads ? agent : null;

    private static bool IsBelow(string folder, string home) =>
        IsSame(folder, home) || folder.StartsWith(Path.TrimEndingDirectorySeparator(home) + @"\", StringComparison.OrdinalIgnoreCase);

    private static bool IsSame(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);
}
