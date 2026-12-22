namespace Kitbelt.Tools.Agents;

/// <summary>In the order they are shown.</summary>
internal enum AgentItemKind
{
    Instructions,
    Server,
    Plugin,
    Skill,
    Hook,
}

/// <summary>
/// One thing that agents read or use. It never holds a value, an argument or an address, so nothing that shows it
/// can give away a key.
/// </summary>
/// <param name="Path">The file it is written in, or its folder.</param>
internal sealed record AgentItem(AgentItemKind Kind, string Name, string Path)
{
    /// <summary>Who reads it.</summary>
    public IReadOnlyList<string> Agents { get; init; } = [];

    /// <summary>What it does, such as "starts npx" or the description of a skill.</summary>
    public string? About { get; init; }

    /// <summary>Its size in bytes, when it is a whole file.</summary>
    public long? Size { get; init; }

    public bool IsOff { get; init; }

    public bool IsFolder { get; init; }
}

internal static class AgentNames
{
    public const string Claude = "Claude Code";
    public const string Codex = "Codex";
    public const string OpenCode = "OpenCode";
}
