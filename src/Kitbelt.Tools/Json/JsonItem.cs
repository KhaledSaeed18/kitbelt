using System.Globalization;
using System.Numerics;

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
        if (Kind != other.Kind || (Kind == JsonKind.Array && Entries.Count != other.Entries.Count))
        {
            return false;
        }

        return Kind switch
        {
            JsonKind.Text => Text == other.Text,
            JsonKind.Number => CompareNumbers(this, other) == 0,
            JsonKind.Array => Entries.Zip(other.Entries).All(pair => pair.First.Value.SameAs(pair.Second.Value)),
            JsonKind.Object => HasSameEntries(ByName(), other.ByName()),
            _ => true,
        };
    }

    private static bool HasSameEntries(Dictionary<string, JsonItem> one, Dictionary<string, JsonItem> other) =>
        one.Count == other.Count
        && one.All(entry => other.TryGetValue(entry.Key, out var value) && value.SameAs(entry.Value));

    /// <summary>Looking up each name from the start would take seconds for a large object.</summary>
    private Dictionary<string, JsonItem> ByName()
    {
        var values = new Dictionary<string, JsonItem>(Entries.Count);

        foreach (var entry in Entries)
        {
            values[entry.Name!] = entry.Value;
        }

        return values;
    }

    /// <summary>The value with this name. When a name is there twice, the last one counts, as in JavaScript.</summary>
    public JsonItem? Find(string name) => Entries.FindLast(entry => entry.Name == name)?.Value;

    /// <summary>Compares the digits as they are written, because every type of .NET rounds some numbers.</summary>
    public static int CompareNumbers(JsonItem one, JsonItem other)
    {
        var (left, right) = (Parts(one.Written), Parts(other.Written));

        if (left.Sign != right.Sign || left.Sign == 0)
        {
            return left.Sign.CompareTo(right.Sign);
        }

        var size = left.Power.CompareTo(right.Power);
        return left.Sign * (size != 0 ? size : string.CompareOrdinal(left.Digits, right.Digits));
    }

    /// <summary>The number as 0.Digits times ten to the Power, with no zeros around the digits.</summary>
    private static (int Sign, string Digits, BigInteger Power) Parts(string written)
    {
        var number = written.TrimStart('-');
        var e = number.IndexOfAny(['e', 'E']);
        var power = e < 0 ? 0 : BigInteger.Parse(number.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var plain = e < 0 ? number : number[..e];
        var point = plain.IndexOf('.');
        var digits = plain.Replace(".", "");
        var significant = digits.TrimStart('0');

        return significant.Length == 0
            ? (0, "", 0)
            : (
                written[0] == '-' ? -1 : 1,
                significant.TrimEnd('0'),
                power + (point < 0 ? plain.Length : point) - (digits.Length - significant.Length));
    }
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
