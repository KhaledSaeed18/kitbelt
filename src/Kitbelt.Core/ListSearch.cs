using System.Globalization;

namespace Kitbelt.Core;

/// <summary>Finds the rows that contain every typed word. Sections without one are left out.</summary>
public static class ListSearch
{
    public static IReadOnlyList<ListSection> Find(IReadOnlyList<ListSection> sections, string typed)
    {
        var words = Words(typed);

        return
        [
            .. sections
                .Select(section => section with { Rows = [.. section.Rows.Where(row => Fits(section, row, words))] })
                .Where(section => section.Rows.Count > 0),
        ];
    }

    /// <summary>
    /// The words, and whether each one can only be a port, as in :3000 and "port 3000". The same digits
    /// in the command of another program mean nothing then.
    /// </summary>
    private static List<(string Text, bool IsPort)> Words(string typed)
    {
        var words = new List<(string Text, bool IsPort)>();

        foreach (var word in typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var port = TypedPort.Short(word);

            if (words is [.., ("port" or "Port", _)] && port.All(char.IsAsciiDigit))
            {
                words[^1] = (port, true);
            }
            else
            {
                words.Add((port, port != word));
            }
        }

        return words;
    }

    private static bool Fits(ListSection section, ListRow row, List<(string Text, bool IsPort)> words) =>
        words.All(word => HasNumber(row, word.Text) || (!word.IsPort && Fits(section, row, word.Text)));

    private static bool HasNumber(ListRow row, string word) =>
        row.Numbers.Any(number => Text(number).StartsWith(word, StringComparison.Ordinal));

    private static bool Fits(ListSection section, ListRow row, string word) =>
        Contains(row.Name, word)
        || Contains(row.Detail, word)
        || Contains(section.Name, word)
        || (row.Mark?.Split(' ').Any(part => part.StartsWith(word, StringComparison.CurrentCultureIgnoreCase)) ?? false)
        || (row.ExactNumber is { } exact && Text(exact) == word);

    private static bool Contains(string? text, string word) =>
        text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) ?? false;

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
