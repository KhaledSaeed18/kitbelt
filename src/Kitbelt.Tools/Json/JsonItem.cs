using System.Globalization;

namespace Kitbelt.Tools.Json;

internal enum JsonKind
{
    Object,
    Array,
    Text,
    Number,
    True,
    False,
    Null,
}

/// <summary>
/// A JSON value that remembers how it was written, so formatting never changes a number or a text.
/// </summary>
/// <param name="written">A number or a text the way it was written, without the quotes.</param>
internal sealed class JsonItem(JsonKind kind, string written = "")
{
    public JsonKind Kind { get; } = kind;

    public string Written { get; } = written;

    /// <summary>The text itself, without escapes such as \n.</summary>
    public string Text { get; init; } = written;

    /// <summary>What is in an object or an array.</summary>
    public List<JsonEntry> Entries { get; init; } = [];

    /// <summary>Comments after the last entry.</summary>
    public List<string> EndComments { get; } = [];

    public bool IsContainer => Kind is JsonKind.Object or JsonKind.Array;

    public bool SameAs(JsonItem other)
    {
        if (Kind != other.Kind || Entries.Count != other.Entries.Count)
        {
            return false;
        }

        return Kind switch
        {
            JsonKind.Text => Text == other.Text,
            JsonKind.Number => CompareNumbers(this, other) == 0,
            JsonKind.Array => Entries.Zip(other.Entries).All(pair => pair.First.Value.SameAs(pair.Second.Value)),
            JsonKind.Object => Entries.All(entry => other.Find(entry.Name!)?.SameAs(entry.Value) == true),
            _ => true,
        };
    }

    /// <summary>The value with this name. When a name is there twice, the last one counts, as in JavaScript.</summary>
    public JsonItem? Find(string name) => Entries.FindLast(entry => entry.Name == name)?.Value;

    public static int CompareNumbers(JsonItem one, JsonItem other) =>
        Exact(one) is { } left && Exact(other) is { } right
            ? left.CompareTo(right)
            : Rough(one).CompareTo(Rough(other));

    private static decimal? Exact(JsonItem item) =>
        decimal.TryParse(item.Written, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    private static double Rough(JsonItem item) => double.Parse(item.Written, CultureInfo.InvariantCulture);
}

/// <summary>One value in an object or an array, with the comments around it.</summary>
/// <param name="WrittenName">The name with its escapes. Null in an array.</param>
internal sealed record JsonEntry(string? WrittenName, string? Name, JsonItem Value)
{
    /// <summary>Comments on the lines above.</summary>
    public List<string> Before { get; init; } = [];

    /// <summary>Comments behind it, on the same line.</summary>
    public List<string> After { get; } = [];
}
