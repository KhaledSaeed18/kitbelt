using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Layouts;

/// <summary>A part of a screen, in percent, so it fits every screen.</summary>
internal sealed record WindowPlace(string Name, double Left, double Top, double Width, double Height)
{
    public static readonly IReadOnlyList<WindowPlace> Usual =
    [
        new("Left half", 0, 0, 50, 100),
        new("Right half", 50, 0, 50, 100),
        new("Left two thirds", 0, 0, 66.67, 100),
        new("Right third", 66.67, 0, 33.33, 100),
        new("Middle", 15, 8, 70, 84),
    ];

    // People round to 33.4, and three of them are a little more than a screen.
    private const double Most = 100.5;

    /// <summary>What the user edits: a name, and then where it starts and how large it is.</summary>
    public static string Write(IEnumerable<WindowPlace> places) =>
        string.Join('\n', places.Select(place => string.Create(
            CultureInfo.InvariantCulture, $"{place.Name}: {place.Left:0.##} {place.Top:0.##} {place.Width:0.##} {place.Height:0.##}")));

    /// <returns>The places, or what is wrong with the first line that has a mistake.</returns>
    public static (IReadOnlyList<WindowPlace> Places, string? Problem) Read(string text)
    {
        var places = new List<WindowPlace>();

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = line.LastIndexOf(':');
            var name = colon < 0 ? "" : line[..colon].Trim();
            var numbers = line[(colon + 1)..].Replace("%", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(number => double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : -1)
                .ToArray();

            if (name.Length == 0 || numbers.Length != 4 || numbers.Any(number => number < 0))
            {
                return ([], $"\"{line}\" needs a name and four numbers, such as Left half: 0 0 50 100.");
            }

            if (numbers[2] < 5 || numbers[3] < 5 || numbers[0] + numbers[2] > Most || numbers[1] + numbers[3] > Most)
            {
                return ([], $"{name} doesn't fit on a screen. The numbers are percent: left, top, width and height.");
            }

            if (places.Any(place => place.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)))
            {
                return ([], $"There are two places with the name {name}.");
            }

            places.Add(new(name, numbers[0], numbers[1], numbers[2], numbers[3]));
        }

        return (places, null);
    }

    /// <summary>Where it is on a screen. Places next to each other leave no gap.</summary>
    /// <param name="free">The part of the screen without the taskbar.</param>
    public ScreenArea On(ScreenArea free)
    {
        var left = At(Left, free.Width);
        var top = At(Top, free.Height);
        return new(free.Left + left, free.Top + top, At(Left + Width, free.Width) - left, At(Top + Height, free.Height) - top);
    }

    /// <summary>The place that an area takes on a screen. It can reach over the edge.</summary>
    public static WindowPlace Of(ScreenArea area, ScreenArea free) => new(
        "",
        Percent(area.Left - free.Left, free.Width),
        Percent(area.Top - free.Top, free.Height),
        Percent(area.Width, free.Width),
        Percent(area.Height, free.Height));

    private static int At(double percent, int size) => (int)Math.Round(Math.Abs(percent - 100) < 0.5 ? size : size * percent / 100);

    private static double Percent(int part, int size) => Math.Round(part * 100.0 / Math.Max(1, size), 3);
}
