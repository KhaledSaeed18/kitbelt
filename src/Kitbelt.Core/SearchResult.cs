namespace Kitbelt.Core;

/// <summary>Something that search shows: a tool, or anything on the PC that can be opened.</summary>
/// <param name="Kind">What it is, in a word or two.</param>
public sealed record SearchResult(string Name, string Detail, string Kind, string Icon)
{
    /// <summary>The tool to show, or null when it is something else.</summary>
    public Tool? Tool { get; init; }

    /// <summary>What to open when it isn't a tool: a file, a folder, a web address or an app.</summary>
    public string Target { get; init; } = "";

    /// <summary>Whether it is shown in its folder, and not opened.</summary>
    public bool IsOnlyShown { get; init; }

    /// <summary>What finds it besides its name.</summary>
    internal IReadOnlyList<string> OtherWords { get; init; } = [];

    /// <summary>A text that finds it too, but only after everything that fits better.</summary>
    internal string More { get; init; } = "";

    public static SearchResult Of(Tool tool) => new(tool.Name, tool.Description, tool.Group.Name, tool.Icon)
    {
        Tool = tool,
        OtherWords = tool.OtherWords,
        More = $"{tool.Description} {tool.Section} {tool.Group.Name}",
    };

    public static SearchResult Of(InstalledApp app) => new(app.Name, "Installed on this PC", "App", "\uE71D")
    {
        Target = app.Target,
        OtherWords = Initials(app.Name) is { } initials ? [initials] : [],
    };

    /// <param name="folder">With a \ at the end, or Windows could start a program with the same name.</param>
    public static SearchResult OfProject(string name, string folder) => new(name, Path.TrimEndingDirectorySeparator(folder), "Project", "\uE8B7")
    {
        Target = folder,
    };

    public static SearchResult OfLink(string name, string target) => new(name, target, "Link", "\uE71B")
    {
        Target = target,
        More = target,
    };

    public static SearchResult Of(NamedFile file) =>
        file.IsFolder ? new(file.Name, file.Path, "Folder", "\uE8B7") { Target = file.Path + Path.DirectorySeparatorChar }
        : new(file.Name, file.Folder, "File", "\uE8A5") { Target = file.Path, IsOnlyShown = file.IsProgram };

    /// <summary>What a screen reader says for it in a list.</summary>
    public override string ToString() => Name;

    /// <summary>People type vsc for Visual Studio Code. Two letters would find too much.</summary>
    private static string? Initials(string name)
    {
        var words = SearchText.From(name).Words;
        return words.Count >= 3 ? string.Concat(words.Select(word => word[0])) : null;
    }
}

/// <summary>Finds tools and everything else in one list. Among equally good ones, tools come first.</summary>
public sealed class CombinedSearch
{
    /// <summary>Files come after everything else, and always find some room.</summary>
    public const int MaxWithFiles = ToolSearch.MaxResults + 2;

    private readonly SearchEntry<SearchResult>[] _entries;

    private readonly FileNames _files;

    public CombinedSearch(IEnumerable<Tool> tools, IEnumerable<SearchResult> others, FileNames files)
    {
        _files = files;
        _entries =
        [
            .. tools.Select(SearchResult.Of).Concat(others)
                .Select(result => new SearchEntry<SearchResult>(result, result.Name, result.OtherWords, result.More)),
        ];
    }

    public IReadOnlyList<SearchResult> Find(string text)
    {
        if (SearchWords.From(text) is not { } words)
        {
            return [];
        }

        var found = SearchEntry<SearchResult>.Best(_entries, words).Take(ToolSearch.MaxResults).Select(best => best.Thing).ToArray();
        var known = found.Select(result => result.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A project is a folder too, and is in the list already.
        var files = _files.Find(text, MaxWithFiles)
            .Select(SearchResult.Of)
            .Where(file => !known.Contains(file.Target));

        return [.. found.Concat(files).Take(MaxWithFiles)];
    }
}
