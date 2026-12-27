using System.Globalization;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Snippets;

/// <param name="Back">How many letters the cursor goes back after the text is there.</param>
public sealed record FilledSnippet(string Text, int Back);

/// <summary>Fills in what changes, such as {date}.</summary>
public static partial class SnippetText
{
    private const string Cursor = "{cursor}";

    /// <param name="text">With \n at the end of each line.</param>
    /// <param name="clipboard">Only asked when the text needs it.</param>
    public static FilledSnippet Fill(string text, DateTime now, Func<string?> clipboard)
    {
        // First the cursor, because what is filled in can have the same word in it.
        var place = text.IndexOf(Cursor, StringComparison.OrdinalIgnoreCase);
        var before = FillParts(place < 0 ? text : text[..place], now, clipboard);
        var after = place < 0 ? "" : FillParts(text[(place + Cursor.Length)..], now, clipboard);

        return new(before + after, new StringInfo(after).LengthInTextElements);
    }

    private static string FillParts(string text, DateTime now, Func<string?> clipboard) =>
        Part().Replace(text, part => part.Groups["name"].Value.ToLowerInvariant() switch
        {
            "clipboard" => (clipboard() ?? "").Replace("\r\n", "\n"),
            "date" => Format(part, now, "d"),
            "time" => Format(part, now, "t"),
            _ => part.Value,
        });

    /// <summary>In the way of Windows, or in the one that is given, such as {date:yyyy-MM-dd}.</summary>
    private static string Format(Match part, DateTime now, string usual)
    {
        try
        {
            return part.Groups["format"] is { Success: true, Value: var format }
                ? now.ToString(format, CultureInfo.CurrentCulture)
                : now.ToString(usual, CultureInfo.CurrentCulture);
        }
        catch (FormatException)
        {
            return part.Value;
        }
    }

    [GeneratedRegex(@"\{(?<name>date|time|clipboard)(:(?<format>[^{}\n]+))?\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Part();
}
