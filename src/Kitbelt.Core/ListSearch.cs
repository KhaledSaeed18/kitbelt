using System.Globalization;

namespace Kitbelt.Core;

/// <summary>Finds the rows that contain every typed word. Sections without one are left out.</summary>
public static class ListSearch
{
    /// <summary>For a search that is still being typed, so 30 finds port 3000 too.</summary>
    public static IReadOnlyList<ListSection> Find(IReadOnlyList<ListSection> sections, string typed) =>
        Find(sections, Words(typed), isWhole: false);

    /// <summary>
    /// For a search that was typed to its end. A number has to be a whole port, process or word of the name
    /// then, because 80 isn't 8080, and the same digits in a command mean nothing.
    /// </summary>
    public static IReadOnlyList<ListSection> FindWhole(IReadOnlyList<ListSection> sections, string typed) =>
        Find(sections, Words(typed), isWhole: true);

    private static IReadOnlyList<ListSection> Find(
        IReadOnlyList<ListSection> sections, List<(string Text, bool IsPort)> words, bool isWhole)
    {
        return
        [
            .. sections
                .Select(section => section with { Rows = [.. section.Rows.Where(row => Fits(section, row, words, isWhole))] })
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

    private static bool Fits(ListSection section, ListRow row, List<(string Text, bool IsPort)> words, bool isWhole) =>
        words.All(word => HasNumber(row, word.Text, isWhole)
            || (!word.IsPort
                && (isWhole && word.Text.All(char.IsAsciiDigit)
                    ? HasExactNumber(row, word.Text) || NumbersIn(row.Name).Contains(word.Text) || Contains(row.FoundBy, word.Text)
                    : Fits(section, row, word.Text))));

    /// <summary>Such as the day in "Monday, December 7".</summary>
    private static IEnumerable<string> NumbersIn(string name) =>
        name.Split([' ', ',']).Where(part => part.Length > 0 && part.All(char.IsAsciiDigit));

    private static bool HasNumber(ListRow row, string word, bool isWhole) =>
        row.Numbers.Any(number => isWhole ? Text(number) == word : Text(number).StartsWith(word, StringComparison.Ordinal));

    private static bool HasExactNumber(ListRow row, string word) => row.ExactNumber is { } exact && Text(exact) == word;

    private static bool Fits(ListSection section, ListRow row, string word) =>
        Contains(row.Name, word)
        || Contains(row.Detail, word)
        || Contains(row.FoundBy, word)
        || Contains(section.Name, word)
        || (row.Mark?.Split(' ').Any(part => part.StartsWith(word, StringComparison.CurrentCultureIgnoreCase)) ?? false)
        || HasExactNumber(row, word);

    private static bool Contains(string? text, string word) =>
        text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) ?? false;

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
