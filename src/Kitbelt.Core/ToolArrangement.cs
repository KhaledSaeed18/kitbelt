namespace Kitbelt.Core;

/// <summary>Which tools the user wants to see, and the name, the group and the shortcut of each one.</summary>
public sealed class ToolArrangement
{
    /// <summary>The heading for tools from other groups, on a page where every tool has one.</summary>
    public const string MovedSection = "Moved here";

    private IReadOnlyList<Tool> _tools;
    private HashSet<string> _hidden = [];

    public ToolArrangement(IReadOnlyList<Tool> tools)
    {
        _tools = tools;
        Arrange();
    }

    /// <summary>Raised when something changed, here or in the settings file.</summary>
    public event Action? Changed;

    /// <summary>Every tool, also the hidden ones. Those from other groups come last.</summary>
    public IReadOnlyList<Tool> All { get; private set; } = [];

    /// <summary>The tools for the menu, the home page and search.</summary>
    public IReadOnlyList<Tool> Shown { get; private set; } = [];

    // What to save. All of it includes tools this Kitbelt doesn't have, so their entries aren't lost.

    /// <summary>The ids of the hidden tools.</summary>
    public IReadOnlyList<string> Hidden { get; private set; } = [];

    /// <summary>The names that differ from the original ones, by tool id.</summary>
    public Dictionary<string, string> Names { get; private set; } = [];

    /// <summary>The ids of the groups that differ from the original ones, by tool id.</summary>
    public Dictionary<string, string> Groups { get; private set; } = [];

    /// <summary>What opens a tool from anywhere, by tool id. A file edited by hand can hold anything here.</summary>
    public Dictionary<string, string> Shortcuts { get; private set; } = [];

    /// <summary>Goes on with other tools. The names, groups and shortcuts of all stay, also of those that are gone.</summary>
    public void Use(IReadOnlyList<Tool> tools)
    {
        _tools = tools;
        Arrange();
        Changed?.Invoke();
    }

    /// <summary>Takes over what was saved.</summary>
    public void Restore(
        IReadOnlyList<string> hidden,
        Dictionary<string, string> names,
        Dictionary<string, string> groups,
        Dictionary<string, string> shortcuts)
    {
        (Hidden, Names, Groups, Shortcuts) = (hidden, names, groups, shortcuts);
        Arrange();
        Changed?.Invoke();
    }

    /// <summary>The tool as it is now called and placed. The one given can be from before a change.</summary>
    public Tool Current(Tool tool) => Find(tool.Id) ?? tool;

    public Tool? Find(string id) => All.FirstOrDefault(tool => tool.Id == id);

    /// <summary>The tool as it came with Kitbelt.</summary>
    public Tool Original(Tool tool) => _tools.FirstOrDefault(original => original.Id == tool.Id) ?? tool;

    /// <summary>Null when the tool has none, or one that can't work.</summary>
    public Shortcut? ShortcutOf(Tool tool) =>
        Shortcuts.GetValueOrDefault(tool.Id) is { } text ? Shortcut.Parse(text) : null;

    public bool IsHidden(Tool tool) => _hidden.Contains(tool.Id);

    public void SetHidden(Tool tool, bool hidden)
    {
        if (hidden != IsHidden(tool))
        {
            Restore(HiddenWith(tool, hidden), Names, Groups, Shortcuts);
        }
    }

    /// <param name="name">Empty for the original one.</param>
    public void Change(Tool tool, string name, ToolGroup group, bool hidden, Shortcut? shortcut = null)
    {
        var original = Original(tool);
        name = OneLine(name);

        Restore(
            HiddenWith(tool, hidden),
            With(Names, tool.Id, name.Length == 0 || name == original.Name ? null : name),
            With(Groups, tool.Id, group == original.Group ? null : group.Id),
            With(Shortcuts, tool.Id, shortcut?.ToString()));
    }

    // Always a copy, because the old one may be what the settings still hold.
    private string[] HiddenWith(Tool tool, bool hidden)
    {
        var others = Hidden.Where(id => id != tool.Id);
        return hidden ? [.. others, tool.Id] : [.. others];
    }

    private static Dictionary<string, string> With(Dictionary<string, string> entries, string id, string? value)
    {
        var changed = new Dictionary<string, string>(entries);
        changed.Remove(id);

        if (value is not null)
        {
            changed[id] = value;
        }

        return changed;
    }

    private static string OneLine(string? name) =>
        string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private void Arrange()
    {
        // A file edited by hand can hold null in place of an id, a name or a group.
        _hidden = [.. Hidden.Where(id => id is not null)];

        var arranged = _tools.Select(Arrange).ToArray();
        All =
        [
            .. arranged.Where(tool => tool.Group == Original(tool).Group),
            .. arranged.Where(tool => tool.Group != Original(tool).Group),
        ];
        Shown = [.. All.Where(tool => !_hidden.Contains(tool.Id))];
    }

    private Tool Arrange(Tool tool)
    {
        var name = OneLine(Names.GetValueOrDefault(tool.Id));

        if (name.Length > 0 && name != tool.Name)
        {
            // Who knows the tool from somewhere else still finds it by its original name.
            tool = tool with { Name = name, OtherWords = [tool.Name, .. tool.OtherWords] };
        }

        if (Groups.GetValueOrDefault(tool.Id) is { } id
            && ToolGroups.All.FirstOrDefault(group => group.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) is { } group
            && group != tool.Group)
        {
            var hasSections = _tools.Any(other => other.Group == group && other.Section is not null);
            tool = tool with { Group = group, Section = hasSections ? MovedSection : null };
        }

        return tool;
    }
}
