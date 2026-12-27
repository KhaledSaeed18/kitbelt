namespace Kitbelt.Core;

/// <summary>Finds tools by name, by their other words and by what they do, best match first.</summary>
public sealed class ToolSearch
{
    /// <summary>As many results as the search panel shows without scrolling.</summary>
    public const int MaxResults = 7;

    private readonly SearchEntry<Tool>[] _entries;
    private readonly TextTool[] _textTools;

    public ToolSearch(IEnumerable<Tool> tools)
    {
        _entries =
        [
            .. tools.Select(tool => new SearchEntry<Tool>(
                tool, tool.Name, tool.OtherWords, $"{tool.Description} {tool.Section} {tool.Group.Name}")),
        ];
        _textTools = [.. _entries.Select(entry => entry.Thing).OfType<TextTool>()];
    }

    /// <summary>The tools that can do something with a text, such as a token or JSON.</summary>
    public IReadOnlyList<TextTool> FindFor(string text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : [.. _textTools.Where(tool => Fits(tool, text)).Take(MaxResults)];

    /// <summary>A bug in one tool must not end the app while someone only searches.</summary>
    private static bool Fits(TextTool tool, string text)
    {
        try
        {
            return tool.Fits?.Invoke(text) == true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>The best matches. Equally good ones keep the order of the tool list.</summary>
    public IReadOnlyList<Tool> Find(string text) =>
        SearchWords.From(text) is { } words
            ? [.. SearchEntry<Tool>.Best(_entries, words).Take(MaxResults).Select(result => result.Thing)]
            : [];
}
