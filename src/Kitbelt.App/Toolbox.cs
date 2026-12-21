using Kitbelt.Core;

namespace Kitbelt;

/// <summary>What the window, the pages and search share.</summary>
public sealed class Toolbox
{
    public Toolbox(IReadOnlyList<Tool> tools)
    {
        Catalog = new(ToolGroups.All, tools);
        Search = new(tools);
        Home = new(tools);
        Arrangement = new(tools);
        Arrangement.Changed += UseArrangement;
    }

    /// <summary>What the user chose to see, and under which name and in which group.</summary>
    public ToolArrangement Arrangement { get; }

    /// <summary>The tools that are shown.</summary>
    public ToolCatalog Catalog { get; private set; }

    /// <inheritdoc cref="Catalog"/>
    public ToolSearch Search { get; private set; }

    public HomeTools Home { get; }

    public ToolOptions Options { get; } = new();

    public ScreenPicker Screen => field ??= new ScreenPicker(Options);

    public BackgroundRunner Background => field ??= new BackgroundRunner(Options);

    /// <summary>Opens search from any app. Null when there is none that works.</summary>
    public Shortcut? Shortcut { get; set; }

    /// <summary>Raised when a tool should be shown, wherever the request came from.</summary>
    public event Action<Tool>? ToolOpened;

    /// <summary>Raised when the tools that are shown, their names or their groups are different.</summary>
    public event Action? Arranged;

    public void Open(Tool tool)
    {
        Home.MarkUsed(tool);
        ToolOpened?.Invoke(Arrangement.Current(tool));
    }

    private void UseArrangement()
    {
        Catalog = new(ToolGroups.All, Arrangement.Shown);
        Search = new(Arrangement.Shown);
        Home.Use(Arrangement.Shown);
        Arranged?.Invoke();
    }
}
