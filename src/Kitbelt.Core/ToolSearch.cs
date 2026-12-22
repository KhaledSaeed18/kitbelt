namespace Kitbelt.Core;

/// <summary>Finds tools by name, by their other words and by what they do, best match first.</summary>
public sealed class ToolSearch
{
    /// <summary>As many results as the search panel shows without scrolling.</summary>
    public const int MaxResults = 7;

    // Words that only connect others, as in "miles to kilometers".
    private static readonly HashSet<string> Fillers =
        ["a", "an", "and", "as", "for", "from", "in", "into", "of", "or", "the", "to", "with"];

    private readonly Entry[] _entries;
    private readonly TextTool[] _textTools;

    public ToolSearch(IEnumerable<Tool> tools)
    {
        _entries = [.. tools.Select(tool => new Entry(tool))];
        _textTools = [.. _entries.Select(entry => entry.Tool).OfType<TextTool>()];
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
    public IReadOnlyList<Tool> Find(string text)
    {
        var query = SearchText.From(text);
        if (query.Words.Count == 0)
        {
            return [];
        }

        var words = query.Words.Where(word => !Fillers.Contains(word)).ToArray();
        if (words.Length == 0)
        {
            words = [.. query.Words];
        }

        var found = Best(entry => entry.Rank(query.Joined, words));
        return found.Count > 0 ? found : Best(entry => entry.RankWithTypo(words));
    }

    private IReadOnlyList<Tool> Best(Func<Entry, Match> rank) =>
        [.. _entries
            .Select(entry => (entry.Tool, Match: rank(entry)))
            .Where(result => result.Match != Match.None)
            .OrderBy(result => result.Match)
            .Take(MaxResults)
            .Select(result => result.Tool)];

    /// <summary>How well a tool fits, best first.</summary>
    private enum Match
    {
        Name,
        OtherWord,
        StartOfName,
        WordsOfName,
        StartOfOtherWord,
        NameAndOtherWords,
        Description,
        InsideName,
        None,
    }

    private sealed class Entry
    {
        private readonly SearchText _name;
        private readonly SearchText[] _others;
        private readonly string[] _nameAndOthers;
        private readonly string[] _everything;

        public Entry(Tool tool)
        {
            Tool = tool;
            _name = SearchText.From(tool.Name);
            _others = [.. tool.OtherWords.Select(SearchText.From)];
            _nameAndOthers = [.. _name.Words, .. _others.SelectMany(other => other.Words)];
            _everything =
            [
                .. _nameAndOthers,
                .. SearchText.From($"{tool.Description} {tool.Section} {tool.Group.Name}").Words,
            ];
        }

        public Tool Tool { get; }

        public Match Rank(string joined, string[] words)
        {
            if (_name.Joined == joined)
            {
                return Match.Name;
            }

            if (_others.Any(other => other.Joined == joined))
            {
                return Match.OtherWord;
            }

            if (Starts(_name.Joined, joined))
            {
                return Match.StartOfName;
            }

            if (AllStart(_name.Words, words))
            {
                return Match.WordsOfName;
            }

            if (_others.Any(other => Starts(other.Joined, joined) || AllStart(other.Words, words)))
            {
                return Match.StartOfOtherWord;
            }

            if (AllStart(_nameAndOthers, words))
            {
                return Match.NameAndOtherWords;
            }

            if (AllStart(_everything, words))
            {
                return Match.Description;
            }

            return joined.Length >= 3 && _name.Joined.Contains(joined, StringComparison.Ordinal)
                ? Match.InsideName
                : Match.None;
        }

        public Match RankWithTypo(string[] words)
        {
            if (words.All(word => _name.Words.Any(known => StartsWithTypo(known, word))))
            {
                return Match.WordsOfName;
            }

            return words.All(word => _nameAndOthers.Any(known => StartsWithTypo(known, word)))
                ? Match.NameAndOtherWords
                : Match.None;
        }
    }

    private static bool Starts(ReadOnlySpan<char> known, ReadOnlySpan<char> typed) =>
        known.StartsWith(typed, StringComparison.Ordinal);

    private static bool AllStart(IReadOnlyList<string> known, string[] typed) =>
        typed.All(word => known.Any(candidate => Starts(candidate, word)));

    /// <summary>
    /// Whether a word starts with what was typed when one letter is wrong, missing, extra or
    /// swapped with the next. In three letters the first has to be right, and one may be missing or
    /// swapped, as in jsn. Shorter input has to be right, or it would match anything.
    /// </summary>
    private static bool StartsWithTypo(ReadOnlySpan<char> known, ReadOnlySpan<char> typed)
    {
        var same = known.CommonPrefixLength(typed);
        if (same == typed.Length)
        {
            return true;
        }

        if (typed.Length < 3 || same == known.Length || (typed.Length == 3 && same == 0))
        {
            return false;
        }

        var knownRest = known[same..];
        var typedRest = typed[same..];

        return Starts(knownRest[1..], typedRest)
            || (typed.Length > 3
                && (Starts(knownRest[1..], typedRest[1..]) || Starts(knownRest, typedRest[1..])))
            || (knownRest.Length > 1 && typedRest.Length > 1
                && knownRest[0] == typedRest[1] && knownRest[1] == typedRest[0]
                && Starts(knownRest[2..], typedRest[2..]));
    }
}
