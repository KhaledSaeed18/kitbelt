using System.Globalization;

namespace Kitbelt.Core;

/// <summary>Finds the rows that contain every typed word. Sections without one are left out.</summary>
public static class ListSearch
{
    public static IReadOnlyList<ListSection> Find(IReadOnlyList<ListSection> sections, string typed)
    {
        string[] words =
            [.. typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(TypedPort.Short)];

        return
        [
            .. sections
                .Select(section => section with { Rows = [.. section.Rows.Where(row => Fits(section, row, words))] })
                .Where(section => section.Rows.Count > 0),
        ];
    }

    private static bool Fits(ListSection section, ListRow row, string[] words) =>
        words.All(word =>
            Contains(row.Name, word)
            || Contains(row.Detail, word)
            || Contains(section.Name, word)
            || (row.Mark?.Split(' ').Any(part => part.StartsWith(word, StringComparison.CurrentCultureIgnoreCase)) ?? false)
            || row.Numbers.Any(number => Text(number).StartsWith(word, StringComparison.Ordinal))
            || (row.ExactNumber is { } exact && Text(exact) == word));

    private static bool Contains(string? text, string word) =>
        text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) ?? false;

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
