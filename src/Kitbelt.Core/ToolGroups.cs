namespace Kitbelt.Core;

/// <summary>The groups of the side menu, in the order they are shown.</summary>
public static class ToolGroups
{
    public static readonly ToolGroup Text = new("text", "Text and data", "\uE8A5");
    public static readonly ToolGroup Screen = new("screen", "Screen and interfaces", "\uE7F4");
    public static readonly ToolGroup Projects = new("projects", "Projects and processes", "\uE8B7");
    public static readonly ToolGroup Agents = new("agents", "AI agents", "\uE99A");
    public static readonly ToolGroup Web = new("web", "Web and mobile", "\uE774");
    public static readonly ToolGroup Everyday = new("everyday", "Everyday", "\uE706");
    public static readonly ToolGroup System = new("system", "System", "\uE770");

    /// <summary>The user's own tools. The menu shows it apart from the others.</summary>
    public static readonly ToolGroup Mine = new("mine", "My tools", "\uE77B");

    public static IReadOnlyList<ToolGroup> All { get; } =
        [Text, Screen, Projects, Agents, Web, Everyday, System, Mine];
}
