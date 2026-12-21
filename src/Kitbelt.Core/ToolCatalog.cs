namespace Kitbelt.Core;

/// <summary>Tools of one group that are shown together, under a heading if they have one.</summary>
public sealed record ToolSection(string? Name, IReadOnlyList<Tool> Tools);

/// <summary>The groups and tools the app shows.</summary>
public sealed class ToolCatalog
{
    private readonly Dictionary<string, IReadOnlyList<ToolSection>> _sections;

    public ToolCatalog(IReadOnlyList<ToolGroup> groups, IReadOnlyList<Tool> tools)
    {
        Groups = groups;
        Tools = tools;

        if (tools.GroupBy(tool => tool.Id).FirstOrDefault(same => same.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"Two tools have the id \"{twice.Key}\".", nameof(tools));
        }

        if (tools.FirstOrDefault(tool => !groups.Contains(tool.Group)) is { } lost)
        {
            throw new ArgumentException($"\"{lost.Name}\" is in a group that isn't in the menu.", nameof(tools));
        }

        _sections = groups.ToDictionary(group => group.Id, group => SectionsOf(group, tools));
    }

    public IReadOnlyList<ToolGroup> Groups { get; }

    /// <summary>The groups for the menu. One that is still empty would only be in the way.</summary>
    public IReadOnlyList<ToolGroup> GroupsWithTools => [.. Groups.Where(group => _sections[group.Id].Count > 0)];

    public IReadOnlyList<Tool> Tools { get; }

    /// <summary>The sections of a group, in the order the tool list first names them.</summary>
    public IReadOnlyList<ToolSection> SectionsIn(ToolGroup group) => _sections[group.Id];

    private static IReadOnlyList<ToolSection> SectionsOf(ToolGroup group, IReadOnlyList<Tool> tools) =>
        [.. tools
            .Where(tool => tool.Group == group)
            .GroupBy(tool => tool.Section)
            .Select(section => new ToolSection(section.Key, [.. section]))];
}
