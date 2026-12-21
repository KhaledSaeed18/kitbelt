namespace Kitbelt.Core;

/// <summary>What each shortcut opens, and what is wrong with the others.</summary>
/// <param name="Tools">The tool for each shortcut, or null for search.</param>
/// <param name="Problems">One sentence for each shortcut that can't work.</param>
public sealed record ShortcutPlan(IReadOnlyDictionary<Shortcut, Tool?> Tools, IReadOnlyList<string> Problems)
{
    // Kitbelt itself copies a result with it.
    private static readonly Shortcut Copy = new(ShortcutModifiers.Ctrl | ShortcutModifiers.Shift, 'C');

    /// <param name="search">The shortcut for search as it is in the settings file. Empty for none.</param>
    public static ShortcutPlan From(string search, ToolArrangement arrangement)
    {
        var tools = new Dictionary<Shortcut, Tool?>();
        var problems = new List<string>();
        Add(search, null);

        // The shortcut of a hidden tool rests, as everything else about it.
        foreach (var tool in arrangement.Shown)
        {
            Add(arrangement.Shortcuts.GetValueOrDefault(tool.Id), tool);
        }

        return new ShortcutPlan(tools, problems);

        void Add(string? text, Tool? tool)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (Shortcut.Parse(text) is not { } shortcut)
            {
                problems.Add($"\"{text}\" for {NameOf(tool)} can't be a shortcut. Use one like Ctrl+Alt+K.");
            }
            else if (!tools.TryAdd(shortcut, tool))
            {
                problems.Add($"{shortcut} for {NameOf(tool)} already opens {NameOf(tools[shortcut])}.");
            }
        }
    }

    /// <summary>What to call the thing that a shortcut opens.</summary>
    public static string NameOf(Tool? tool) => tool?.Name ?? "search";

    /// <summary>Why a shortcut that the user presses isn't a good choice, or null when it is one.</summary>
    /// <param name="search">The shortcut for search.</param>
    /// <param name="owner">The tool it is for, or null for search.</param>
    public static string? Objection(Shortcut shortcut, Tool? owner, Shortcut? search, ToolArrangement arrangement)
    {
        if (owner is not null && shortcut == search)
        {
            return $"{shortcut} already opens search.";
        }

        // Also those of hidden tools, or two would have the same one when the tool is shown again.
        if (arrangement.All.FirstOrDefault(tool => tool != owner && arrangement.ShortcutOf(tool) == shortcut) is { } other)
        {
            return $"{shortcut} already opens {other.Name}.";
        }

        if (shortcut == Copy)
        {
            return $"{shortcut} already copies a result in Kitbelt.";
        }

        // It would no longer reach the app the user is in. Ctrl+C is the best known example.
        return shortcut.Modifiers is ShortcutModifiers.Ctrl or ShortcutModifiers.Alt
            ? $"Many apps use {shortcut} themselves. Hold another key too, as in Ctrl+Alt+K."
            : null;
    }
}
