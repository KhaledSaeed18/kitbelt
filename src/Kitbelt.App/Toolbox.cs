using Kitbelt.Core;
using Kitbelt.Native;

namespace Kitbelt;

/// <summary>What the window, the pages and search share.</summary>
public sealed class Toolbox
{
    public Toolbox(IReadOnlyList<Tool> tools)
    {
        Catalog = new(ToolGroups.All, tools);
        Search = SearchIn(tools);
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
    public Shortcut? Shortcut
    {
        get;
        set
        {
            field = value;
            ShortcutChanged?.Invoke();
        }
    }

    /// <summary>How Kitbelt looks now.</summary>
    public LookSettings Look
    {
        get;
        set
        {
            field = value;
            LookChanged?.Invoke();
        }
    } = new();

    internal GlobalShortcuts? Shortcuts { get; set; }

    /// <summary>Raised when another shortcut opens search, or none.</summary>
    public event Action? ShortcutChanged;

    /// <summary>Raised when the user wants another shortcut for search, or none.</summary>
    public event Action<Shortcut?>? ShortcutChosen;

    /// <summary>Raised when Kitbelt looks different.</summary>
    public event Action? LookChanged;

    /// <summary>Raised when the user wants another look.</summary>
    public event Action<LookSettings>? LookChosen;

    /// <summary>Raised when a tool should be shown, wherever the request came from.</summary>
    public event Action<Tool>? ToolOpened;

    /// <summary>Raised when the settings page should be shown.</summary>
    public event Action? SettingsOpened;

    /// <summary>Raised when the user added, changed or removed a tool of their own.</summary>
    public event Action? OwnToolsChanged;

    /// <summary>Raised when the tools that are shown, their names or their groups are different.</summary>
    public event Action? Arranged;

    public void Open(Tool tool)
    {
        Home.MarkUsed(tool);
        ToolOpened?.Invoke(Arrangement.Current(tool));
    }

    /// <summary>Goes on with other tools. What is saved about each one stays.</summary>
    public void Use(IReadOnlyList<Tool> tools)
    {
        Arrangement.Use(tools);
        OwnToolsChanged?.Invoke();
    }

    public void OpenSettings() => SettingsOpened?.Invoke();

    public void ChooseShortcut(Shortcut? shortcut) => ShortcutChosen?.Invoke(shortcut);

    public void ChooseLook(LookSettings look) => LookChosen?.Invoke(look);

    /// <summary>Why a tool, or search when there is none, can't have this shortcut. Null when it can.</summary>
    public string? ObjectionTo(Shortcut shortcut, Tool? owner) =>
        ShortcutPlan.Objection(shortcut, owner, Shortcut, Arrangement)
        ?? (Shortcuts?.CanUse(shortcut) == false ? $"Windows or another app already uses {shortcut}." : null);

    private static ToolSearch SearchIn(IEnumerable<Tool> tools) => new([.. tools, SettingsEntry.Tool]);

    private void UseArrangement()
    {
        Catalog = new(ToolGroups.All, Arrangement.Shown);
        Search = SearchIn(Arrangement.Shown);
        Home.Use(Arrangement.Shown);
        Arranged?.Invoke();
    }
}
