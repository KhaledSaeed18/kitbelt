using System.Globalization;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Rulers;

/// <summary>A line on a screen that stays there.</summary>
/// <param name="Screen">1 for the main screen, then the others from left to right.</param>
/// <param name="IsUpright">Whether it goes from top to bottom.</param>
/// <param name="At">The pixel it covers, counted from the left or from the top edge of that screen.</param>
internal readonly partial record struct Guide(int Screen, bool IsUpright, int At)
{
    /// <summary>Each one is a small window, and nobody can tell more of them apart.</summary>
    public const int Most = 100;

    public static IReadOnlyList<Guide> Read(string text)
    {
        var guides = new List<Guide>();

        foreach (var part in text.Split([',', ';', '\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Pattern().Match(part) is not { Success: true } match)
            {
                throw new FormatException($"“{part}” isn't a guide. Write x or y and a number, such as x 320.");
            }

            guides.Add(new(
                match.Groups["screen"] is { Success: true } screen ? Number(screen) : 1,
                match.Groups["axis"].Value is "x" or "X",
                Number(match.Groups["at"])));
        }

        IReadOnlyList<Guide> sorted = InOrder(guides);

        return sorted.Count <= Most ? sorted : throw new FormatException($"There can be {Most} guides at most.");
    }

    public static string Write(IEnumerable<Guide> guides) => string.Join(", ", InOrder(guides));

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{(IsUpright ? 'x' : 'y')} {At}{(Screen == 1 ? "" : $" on screen {Screen}")}");

    private static Guide[] InOrder(IEnumerable<Guide> guides) =>
        [.. guides.Distinct().OrderBy(guide => guide.Screen).ThenBy(guide => !guide.IsUpright).ThenBy(guide => guide.At)];

    private static int Number(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(?<axis>x|y)\s*[:=]?\s*(?<at>[0-9]{1,5})(\s*px)?(\s+on\s+screen\s+(?<screen>[1-9][0-9]?))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
