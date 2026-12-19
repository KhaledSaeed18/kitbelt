namespace Kitbelt.Core;

/// <summary>One entry of the side menu. A group holds tools, never other groups.</summary>
/// <param name="Icon">A character from the Segoe Fluent Icons font.</param>
public sealed record ToolGroup(string Id, string Name, string Icon);
