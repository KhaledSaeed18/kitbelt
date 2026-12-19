namespace Kitbelt.Core;

/// <summary>
/// Everything the menu, the group pages, the home page and search need to know about a tool.
/// </summary>
public sealed record Tool
{
    /// <summary>A short name that never changes, so pins survive a rename.</summary>
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>What the tool does, in one short line.</summary>
    public required string Description { get; init; }

    public required ToolGroup Group { get; init; }

    /// <summary>The heading above the tool on its group page. Small groups don't need one.</summary>
    public string? Section { get; init; }

    /// <summary>A character from the Segoe Fluent Icons font.</summary>
    public required string Icon { get; init; }

    /// <summary>Other words people search for. A word belongs to one tool only.</summary>
    public IReadOnlyList<string> OtherWords { get; init; } = [];
}
