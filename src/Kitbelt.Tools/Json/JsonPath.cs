using System.Diagnostics;

namespace Kitbelt.Tools.Json;

/// <summary>A search through JSON, as RFC 9535 describes it: $.items[?@.price &lt; 10].name</summary>
internal sealed class JsonPath(IReadOnlyList<JsonPathStep> steps)
{
    // A few .. in one path can find the same values again and again, until the memory is full.
    private const int MaxFound = 1_000_000;

    /// <summary>Whether it can lead to one value at most.</summary>
    public bool IsSingular { get; } =
        steps.All(step => !step.Deep && step.Selectors is [NameSelector or IndexSelector]);

    /// <summary>Reads a path. The $ at the start may be left out.</summary>
    /// <exception cref="JsonPathMistake">The text isn't a path.</exception>
    public static JsonPath Parse(string text)
    {
        var path = text.Trim();
        var left = text.Length - text.TrimStart().Length;

        if (path.StartsWith('$'))
        {
            return JsonPathParser.Parse(path, left);
        }

        var start = path[0] is '[' or '.' ? "$" : "$.";
        return JsonPathParser.Parse(start + path, left - start.Length);
    }

    /// <summary>Searches a whole document.</summary>
    /// <exception cref="JsonPathMistake">It finds too much, or takes too long.</exception>
    public List<JsonItem> Select(JsonItem document) => Select(document, new JsonPathSearch(document));

    /// <param name="start">Where the path starts: the whole document, or the value that a filter looks at.</param>
    /// <param name="search">The search that this is a part of.</param>
    public List<JsonItem> Select(JsonItem start, JsonPathSearch search)
    {
        List<JsonItem> found = [start];

        foreach (var step in steps)
        {
            var from = step.Deep ? found.SelectMany(item => WithEverythingInside(item, search)) : found;
            var next = new List<JsonItem>();

            foreach (var item in from.SelectMany(item => step.Selectors.SelectMany(selector => selector.Select(item, search))))
            {
                if (next.Count == MaxFound)
                {
                    throw new JsonPathMistake("This path finds more than a million values. Use fewer .. in it.", 0);
                }

                next.Add(item);
            }

            found = next;
        }

        return found;
    }

    private static IEnumerable<JsonItem> WithEverythingInside(JsonItem item, JsonPathSearch search)
    {
        var next = new Stack<JsonItem>([item]);

        while (next.TryPop(out var current))
        {
            search.TimeLeft();
            yield return current;

            for (var index = current.Entries.Count - 1; index >= 0; index--)
            {
                next.Push(current.Entries[index].Value);
            }
        }
    }
}

/// <summary>One search through a document, with everything its filters look for in it.</summary>
/// <param name="root">The whole document, for filters that look at it.</param>
/// <param name="maxTime">How long it may take, or null for the usual time.</param>
internal sealed class JsonPathSearch(JsonItem root, TimeSpan? maxTime = null)
{
    private readonly TimeSpan _maxTime = maxTime ?? TimeSpan.FromSeconds(5);

    private readonly long _start = Stopwatch.GetTimestamp();

    public JsonItem Root => root;

    /// <exception cref="JsonPathMistake">There is none left.</exception>
    public TimeSpan TimeLeft()
    {
        var left = _maxTime - Stopwatch.GetElapsedTime(_start);
        return left > TimeSpan.Zero ? left : throw TooLong();
    }

    public static JsonPathMistake TooLong() => new(
        "This takes too long, so Kitbelt stopped it. The usual reason is a .. inside a filter, or a pattern with a repeat inside a repeat.",
        0);
}

internal sealed class JsonPathMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <param name="Deep">Whether it also looks at everything further inside, as in $..name.</param>
internal sealed record JsonPathStep(bool Deep, IReadOnlyList<JsonPathSelector> Selectors);

internal abstract record JsonPathSelector
{
    public abstract IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search);
}

internal sealed record NameSelector(string Name) : JsonPathSelector
{
    public override IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search) =>
        item.Kind == JsonKind.Object && item.Find(Name) is { } found ? [found] : [];
}

internal sealed record IndexSelector(long Index) : JsonPathSelector
{
    public override IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search)
    {
        // A negative index counts from the end.
        var index = Index < 0 ? item.Entries.Count + Index : Index;

        return item.Kind == JsonKind.Array && index >= 0 && index < item.Entries.Count
            ? [item.Entries[(int)index].Value]
            : [];
    }
}

internal sealed record AllSelector : JsonPathSelector
{
    public override IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search) =>
        item.Entries.Select(entry => entry.Value);
}

internal sealed record SliceSelector(long? Start, long? End, long Step) : JsonPathSelector
{
    public override IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search)
    {
        if (item.Kind != JsonKind.Array || Step == 0)
        {
            yield break;
        }

        var count = item.Entries.Count;
        long Limit(long at, long lowest, long highest) => Math.Clamp(at < 0 ? count + at : at, lowest, highest);

        if (Step > 0)
        {
            var end = Limit(End ?? count, 0, count);

            for (var at = Limit(Start ?? 0, 0, count); at < end; at += Step)
            {
                yield return item.Entries[(int)at].Value;
            }
        }
        else
        {
            var end = End is { } given ? Limit(given, -1, count - 1) : -1;

            for (var at = count == 0 ? -1 : Limit(Start ?? count - 1, -1, count - 1); at > end; at += Step)
            {
                yield return item.Entries[(int)at].Value;
            }
        }
    }
}

internal sealed record FilterSelector(JsonPathTest Test) : JsonPathSelector
{
    public override IEnumerable<JsonItem> Select(JsonItem item, JsonPathSearch search) =>
        item.Entries.Select(entry => entry.Value).Where(value => search.TimeLeft() > TimeSpan.Zero && Test(value, search));
}
