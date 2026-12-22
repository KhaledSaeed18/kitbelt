using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Json;

/// <summary>What a filter asks about a value.</summary>
internal delegate bool JsonPathTest(JsonItem current, JsonPathSearch search);

/// <summary>A value that a filter compares. Null when there is none.</summary>
internal delegate JsonItem? JsonPathValue(JsonItem current, JsonPathSearch search);

/// <summary>How filters compare values, and the functions they can use.</summary>
internal static class JsonPathFilter
{
    public static bool Compare(JsonItem? left, string comparison, JsonItem? right) => comparison switch
    {
        "==" => Same(left, right),
        "!=" => !Same(left, right),
        "<" => Less(left, right),
        ">" => Less(right, left),
        "<=" => Less(left, right) || Same(left, right),
        _ => Less(right, left) || Same(left, right),
    };

    /// <summary>The number of characters, or of values inside.</summary>
    public static JsonItem? Length(JsonItem? item) => item switch
    {
        { Kind: JsonKind.Text } => Number(item.Text.EnumerateRunes().Count()),
        { IsContainer: true } => Number(item.Entries.Count),
        _ => null,
    };

    public static JsonItem Number(int number) =>
        new(JsonKind.Number, number.ToString(CultureInfo.InvariantCulture));

    /// <param name="whole">Whether the pattern has to fit the whole text, not only a part of it.</param>
    public static bool Matches(JsonItem? text, JsonItem? pattern, JsonPathSearch search, bool whole)
    {
        if (text?.Kind != JsonKind.Text || pattern?.Kind != JsonKind.Text)
        {
            return false;
        }

        try
        {
            var regex = ToDotNet(pattern.Text);
            return Regex.IsMatch(
                text.Text,
                whole ? $@"\A(?:{regex})\z" : regex,
                RegexOptions.CultureInvariant,
                search.TimeLeft());
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            throw JsonPathSearch.TooLong();
        }
    }

    private static bool Same(JsonItem? left, JsonItem? right) =>
        left is null || right is null ? left == right : left.SameAs(right);

    private static bool Less(JsonItem? left, JsonItem? right) => (left?.Kind, right?.Kind) switch
    {
        (JsonKind.Number, JsonKind.Number) => JsonItem.CompareNumbers(left!, right!) < 0,
        (JsonKind.Text, JsonKind.Text) => string.CompareOrdinal(left!.Text, right!.Text) < 0,
        _ => false,
    };

    /// <summary>In JSONPath, a dot fits neither kind of line break, and it fits an emoji as one character.</summary>
    private static string ToDotNet(string pattern)
    {
        const string anyCharacter = @"(?:[^\n\r\uD800-\uDFFF]|[\uD800-\uDBFF][\uDC00-\uDFFF])";

        var regex = new StringBuilder();
        var inClass = false;

        for (var at = 0; at < pattern.Length; at++)
        {
            switch (pattern[at])
            {
                case '\\' when at + 1 < pattern.Length:
                    regex.Append(pattern, at++, 2);
                    continue;
                case '[':
                    inClass = true;
                    break;
                case ']':
                    inClass = false;
                    break;
                case '.' when !inClass:
                    regex.Append(anyCharacter);
                    continue;
            }

            regex.Append(pattern[at]);
        }

        return regex.ToString();
    }
}
