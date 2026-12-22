namespace Kitbelt.Core;

/// <summary>
/// Everything the menu, the group pages, the home page and search need to know about a tool.
/// </summary>
public record Tool
{
    /// <summary>A short name that never changes, so pins survive a rename.</summary>
    public required string Id { get; init; }

    /// <summary>What to type for it in a terminal. Only a long id needs a shorter word.</summary>
    public string Command { get => field ?? Id; init; }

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

    public IReadOnlyList<ToolOption> Options { get; init; } = [];

    /// <summary>Where a tool of the user's own is. Null for those that come with Kitbelt.</summary>
    public string? Folder { get; init; }

    /// <summary>It stays the same tool when the user gives it another name or group.</summary>
    public virtual bool Equals(Tool? other) =>
        other is not null && EqualityContract == other.EqualityContract && Id == other.Id;

    public override int GetHashCode() => Id.GetHashCode();

    /// <summary>What a screen reader says for it in a list.</summary>
    public sealed override string ToString() => Name;
}

/// <summary>Something the user can choose for a tool. The first choice is the default.</summary>
/// <param name="Id">Its name in the settings file.</param>
/// <param name="Choices">They are shown and saved as they are written here.</param>
public sealed record ToolOption(string Id, string Name, params IReadOnlyList<string> Choices)
{
    /// <summary>It is about something that a command in a terminal doesn't do.</summary>
    public bool IsOnlyForApp { get; init; }
}
