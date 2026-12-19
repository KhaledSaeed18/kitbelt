using Kitbelt.Core;

namespace Kitbelt.Tools;

/// <summary>The built-in tools. A new tool gets one entry here and then shows up everywhere.</summary>
public static class ToolList
{
    public static IReadOnlyList<Tool> All { get; } = [];
}
