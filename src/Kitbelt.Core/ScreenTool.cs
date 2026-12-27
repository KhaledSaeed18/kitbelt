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

    /// <summary>
    /// For tools that want the text in an area: gets what Windows recognized there, and the choice for every
    /// option. Its result takes the place of the one from <see cref="Read"/>.
    /// </summary>
    public Func<IReadOnlyList<ScreenLine>, IReadOnlyDictionary<string, string>, ScreenResult>? ReadText { get; init; }

    /// <summary>
    /// Called before <see cref="ReadText"/>, away from the thread of the window, with the pixels of the area and how wide
    /// and high it is. Null when there is only text.
    /// </summary>
    public Func<byte[], int, int, ScreenResult?>? ReadPicture { get; init; }

    /// <summary>Whether it keeps the picture of the area. Then a click copies that, and not the text.</summary>
    public bool TakesPicture { get; init; }

    /// <summary>What the button on its page says.</summary>
    public required string Start { get; init; }

    /// <summary>What the user aims at.</summary>
    public ScreenAim Aim { get; init; }

    /// <summary>The ways to show the screen, for tools where the user only looks. It starts with the first one.</summary>
    public IReadOnlyList<ScreenView> Views { get; init; } = [];

    /// <summary>For tools that don't need the screen when the user knows what is on it.</summary>
    public ScreenTyping? Typing { get; init; }

    /// <summary>What a click does on the last pixel, while the user aims.</summary>
    public string ClickNote { get; init; } = "Click to copy";

    /// <summary>What a click will do, shown on the page until there is a result.</summary>
    public required string Hint { get; init; }
}

/// <param name="Hint">What to type, shown while there is nothing.</param>
/// <param name="Unclear">What to say while it can't be read.</param>
/// <param name="Read">Called after every change. Returns null for what it can't read.</param>
public sealed record ScreenTyping(string Hint, string Unclear, Func<string, ScreenResult?> Read);

public enum ScreenAim
{
    Pixel,

    /// <summary>Two pixels that have something to do with each other.</summary>
    TwoPixels,

    /// <summary>Two pixels that are the corners of an area. It gets a frame.</summary>
    Area,

    /// <summary>A part of an app, such as a button.</summary>
    Part,

    /// <summary>A click takes the window there, and a drag takes an area.</summary>
    AreaOrWindow,

    /// <summary>Nothing. The whole screen is shown in one of the views of the tool, and a click goes to the next.</summary>
    View,
}

/// <param name="Name">What the user sees while it is shown.</param>
/// <param name="Change">
/// Gets all pixels of the screen, with one byte for each of blue, green and red, and one that isn't used. Gives
/// back as many new ones, and leaves the old ones alone. Null for the screen as it is.
/// </param>
public sealed record ScreenView(string Name, Func<byte[], byte[]>? Change);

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

    /// <summary>
    /// The window there. For tools that take windows it is the whole screen where there is none, and for those
    /// that take parts it is null then.
    /// </summary>
    public ScreenArea? Window { get; init; }

    /// <summary>
    /// What the window there consists of, only for tools that take parts. Null while it is still being read, and
    /// empty when there is no window or it says nothing.
    /// </summary>
    public IReadOnlyList<ScreenPart>? Parts { get; init; }

    /// <summary>The display scaling there, 1 for 100%. Of two pixels it is that of the first.</summary>
    public double Scale { get; init; } = 1;
}

/// <summary>Something in a window that the app describes, such as a button or a text.</summary>
/// <param name="Id">What the developers call it. Often empty.</param>
public sealed record ScreenPart(string Role, string Name, string Id, ScreenArea Area);

/// <summary>A line with a text next to it, to show how far apart two things are.</summary>
/// <param name="Line">One pixel wide in one of the two directions.</param>
public sealed record ScreenGap(ScreenArea Line, string Text);

/// <summary>Words that Windows sees as one line. One row on the screen can be several of them.</summary>
public sealed record ScreenLine(IReadOnlyList<ScreenWord> Words);

/// <param name="Area">Where it is. Only the distances between words count.</param>
public sealed record ScreenWord(string Text, ScreenArea Area);

/// <param name="Text">What a click copies. When it is empty, nothing is copied.</param>
public sealed record ScreenResult(string Text)
{
    /// <summary>What it means, in two or three words. It is shown while the user aims, and never copied.</summary>
    public string? Remark { get; init; }

    /// <summary>What gets a frame while the user aims, for tools that take parts.</summary>
    public ScreenArea? Marked { get; init; }

    /// <summary>Lines to show around it.</summary>
    public IReadOnlyList<ScreenGap> Gaps { get; init; } = [];

    /// <summary>Why there is nothing to copy.</summary>
    public string? Problem { get; init; }

    /// <summary>What was kept, for tools that take a picture.</summary>
    public Screenshot? Screenshot { get; init; }

    /// <summary>Whether the text can have many lines, so the page needs a box for it.</summary>
    public bool IsLong { get; init; }

    /// <summary>A color to show next to the text.</summary>
    public Rgb? Color { get; init; }

    /// <summary>The color of a text to show on the other one.</summary>
    public Rgb? TextColor { get; init; }

    /// <summary>Everything worth copying. The page lists it.</summary>
    public IReadOnlyList<ScreenValue> Values { get; init; } = [];
}

public sealed record ScreenValue(string Name, string Text)
{
    /// <summary>Whether anyone would paste it somewhere.</summary>
    public bool IsToCopy { get; init; } = true;
}
