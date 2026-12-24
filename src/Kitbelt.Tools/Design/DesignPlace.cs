using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.OnTop;

namespace Kitbelt.Tools.Design;

/// <summary>Where the upper left corner of the design is. The main screen starts at 0, 0.</summary>
internal readonly partial record struct DesignPlace(int X, int Y)
{
    /// <param name="text">An empty one is the corner of the main screen.</param>
    public static DesignPlace Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        return Pattern().Match(text) is { Success: true } match
            ? new(Number(match.Groups["x"]), Number(match.Groups["y"]))
            : throw new FormatException($"“{text.Trim()}” isn't a place. Write it such as x 100, y 80.");
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"x {X}, y {Y}");

    /// <summary>
    /// The screen it belongs to: the one with this corner, or else the closest one.
    /// </summary>
    public DesktopScreen ScreenOf(IReadOnlyList<DesktopScreen> screens)
    {
        var (x, y) = (X, Y);
        return screens.MinBy(screen =>
        {
            var area = screen.Area;
            double across = Math.Max(Math.Max(area.Left - x, x - (area.Left + area.Width - 1)), 0);
            double down = Math.Max(Math.Max(area.Top - y, y - (area.Top + area.Height - 1)), 0);
            return (across * across) + (down * down);
        });
    }

    /// <summary>The handle lies above the corner, and always where the user can reach it.</summary>
    public ScreenArea HandleFor(int width, int height, ScreenArea free) => new(
        Math.Clamp(X, free.Left, Math.Max(free.Left, free.Left + free.Width - width)),
        Math.Clamp(Y - height, free.Top, Math.Max(free.Top, free.Top + free.Height - height)),
        width, height);

    private static int Number(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\s*(x\s*[:=]?\s*)?(?<x>-?[0-9]{1,5})\s*[,; ]\s*(y\s*[:=]?\s*)?(?<y>-?[0-9]{1,5})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
