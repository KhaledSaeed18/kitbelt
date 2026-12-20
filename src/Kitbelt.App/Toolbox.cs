using Kitbelt.Core;

namespace Kitbelt;

/// <summary>What the window, the pages and search share.</summary>
public sealed class Toolbox(IReadOnlyList<Tool> tools)
{
    public ToolCatalog Catalog { get; } = new(ToolGroups.All, tools);

    public ToolSearch Search { get; } = new(tools);

    public HomeTools Home { get; } = new(tools);

    public ToolOptions Options { get; } = new();

    public ScreenPicker Screen => field ??= new ScreenPicker(Options);

    public BackgroundRunner Background => field ??= new BackgroundRunner(Options);

    /// <summary>Opens search from any app. Null when there is none that works.</summary>
    public Shortcut? Shortcut { get; set; }

    /// <summary>Raised when a tool should be shown, wherever the request came from.</summary>
    public event Action<Tool>? ToolOpened;

    public void Open(Tool tool)
    {
        Home.MarkUsed(tool);
        ToolOpened?.Invoke(tool);
    }
}
