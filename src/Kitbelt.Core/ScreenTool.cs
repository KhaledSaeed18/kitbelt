namespace Kitbelt.Core;

/// <summary>
/// A tool that reads something from the screen. All of them share one page and the zoomed-in view
/// for aiming, so a new one only has to say what is at a pixel.
/// </summary>
public sealed record ScreenTool : Tool
{
    /// <summary>
    /// Called for every pixel the user aims at, on the thread of the window, so it has to be quick. It
    /// gets the choice for every option of the tool, by option id.
    /// </summary>
    public required Func<ScreenSpot, IReadOnlyDictionary<string, string>, ScreenResult> Read { get; init; }

    /// <summary>What the button on its page says.</summary>
    public required string Start { get; init; }

    /// <summary>What the user aims at.</summary>
    public ScreenAim Aim { get; init; }

    /// <summary>What a click does on the last pixel, while the user aims.</summary>
    public string ClickNote { get; init; } = "Click to copy";

    /// <summary>What a click will do, shown on the page until there is a result.</summary>
    public required string Hint { get; init; }
}

public enum ScreenAim
{
    Pixel,

    /// <summary>Two pixels that have something to do with each other.</summary>
    TwoPixels,

    /// <summary>Two pixels that are the corners of an area. It gets a frame.</summary>
    Area,
}

/// <summary>A picture of everything on screen. Its first pixel is at 0, 0.</summary>
public interface IScreenPicture
{
    Rgb this[int x, int y] { get; }
}

/// <summary>The pixel the user aims at.</summary>
public readonly record struct ScreenSpot(IScreenPicture Picture, int X, int Y)
{
    /// <summary>The first pixel, for tools that take two. Null before it was chosen.</summary>
    public (int X, int Y)? First { get; init; }

    /// <summary>From the first pixel to this one.</summary>
    public ScreenArea? Area => First is { } first ? ScreenArea.Between(first.X, first.Y, X, Y) : null;

    /// <summary>The display scaling there, 1 for 100%. Of two pixels it is that of the first.</summary>
    public double Scale { get; init; } = 1;
}

/// <param name="Text">What a click copies.</param>
public sealed record ScreenResult(string Text)
{
    /// <summary>A color to show next to the text.</summary>
    public Rgb? Color { get; init; }

    /// <summary>Everything worth copying. The page lists it.</summary>
    public IReadOnlyList<ScreenValue> Values { get; init; } = [];
}

public sealed record ScreenValue(string Name, string Text);
