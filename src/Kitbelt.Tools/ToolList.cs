using Kitbelt.Core;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools;

/// <summary>The built-in tools. A new tool gets one entry here and then shows up everywhere.</summary>
public static class ToolList
{
    public static IReadOnlyList<Tool> All { get; } =
    [
        JsonTool.Tool,
        PortsTool.Tool,
    ];
}
