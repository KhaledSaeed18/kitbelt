namespace Kitbelt.Core;

/// <summary>How well something fits what was typed, best first.</summary>
internal enum SearchMatch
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

/// <summary>What was typed, in the form that is compared.</summary>
internal sealed record SearchWords(string Joined, string[] Words)
{
    // Words that only connect others, as in "miles to kilometers".
    private static readonly HashSet<string> Fillers =
        ["a", "an", "and", "as", "for", "from", "in", "into", "of", "or", "the", "to", "with"];

    /// <returns>Null when there is nothing to search for.</returns>
    public static SearchWords? From(string text)
    {
        var query = SearchText.From(text);
        if (query.Words.Count == 0)
        {
            return null;
        }

        var words = query.Words.Where(word => !Fillers.Contains(word)).ToArray();
        return new(query.Joined, words.Length > 0 ? words : [.. query.Words]);
    }
}

/// <summary>Something that search can find, with all the words that find it.</summary>
internal sealed class SearchEntry<T>
{
    private readonly SearchText _name;
    private readonly SearchText[] _others;
    private readonly string[] _nameAndOthers;
    private readonly string[] _everything;

    /// <param name="more">A text that finds it too, but only after everything that fits better.</param>
    public SearchEntry(T thing, string name, IEnumerable<string> otherWords, string more)
    {
        Thing = thing;
        _name = SearchText.From(name);
        _others = [.. otherWords.Select(SearchText.From)];
        _nameAndOthers = [.. _name.Words, .. _others.SelectMany(other => other.Words)];
        _everything = [.. _nameAndOthers, .. SearchText.From(more).Words];
    }

    public T Thing { get; }

    /// <summary>
    /// What fits, best first. Equally good ones keep their order. A typo is only forgiven when nothing fits
    /// without one.
    /// </summary>
    public static IReadOnlyList<(T Thing, SearchMatch Match)> Best(IReadOnlyList<SearchEntry<T>> entries, SearchWords typed)
    {
        var found = Best(entries, entry => entry.Rank(typed));
        return found.Count > 0 ? found : Best(entries, entry => entry.RankWithTypo(typed));
    }

    private static List<(T Thing, SearchMatch Match)> Best(IReadOnlyList<SearchEntry<T>> entries, Func<SearchEntry<T>, SearchMatch> rank) =>
        [.. entries
            .Select(entry => (entry.Thing, Match: rank(entry)))
            .Where(result => result.Match != SearchMatch.None)
            .OrderBy(result => result.Match)];

    private SearchMatch Rank(SearchWords typed)
    {
        if (_name.Joined == typed.Joined)
        {
            return SearchMatch.Name;
        }

        if (_others.Any(other => other.Joined == typed.Joined))
        {
            return SearchMatch.OtherWord;
        }

        if (Starts(_name.Joined, typed.Joined))
        {
            return SearchMatch.StartOfName;
        }

        if (AllStart(_name.Words, typed.Words))
        {
            return SearchMatch.WordsOfName;
        }

        if (_others.Any(other => Starts(other.Joined, typed.Joined) || AllStart(other.Words, typed.Words)))
        {
            return SearchMatch.StartOfOtherWord;
        }

        if (AllStart(_nameAndOthers, typed.Words))
        {
            return SearchMatch.NameAndOtherWords;
        }

        if (AllStart(_everything, typed.Words))
        {
            return SearchMatch.Description;
        }

        return typed.Joined.Length >= 3 && _name.Joined.Contains(typed.Joined, StringComparison.Ordinal)
            ? SearchMatch.InsideName
            : SearchMatch.None;
    }

    private SearchMatch RankWithTypo(SearchWords typed)
    {
        if (typed.Words.All(word => _name.Words.Any(known => StartsWithTypo(known, word))))
        {
            return SearchMatch.WordsOfName;
        }

        return typed.Words.All(word => _nameAndOthers.Any(known => StartsWithTypo(known, word)))
            ? SearchMatch.NameAndOtherWords
            : SearchMatch.None;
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
