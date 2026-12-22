namespace Kitbelt.Core;

/// <summary>A part of the screen, in real pixels. A screen left of the main one has negative numbers.</summary>
public readonly record struct ScreenArea(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;

    public int Bottom => Top + Height;

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    public bool Contains(ScreenArea other) =>
        other.Left >= Left && other.Right <= Right && other.Top >= Top && other.Bottom <= Bottom;

    /// <summary>The smallest area that has both in it.</summary>
    public ScreenArea With(ScreenArea other)
    {
        int left = Math.Min(Left, other.Left), top = Math.Min(Top, other.Top);
        return new(left, top, Math.Max(Right, other.Right) - left, Math.Max(Bottom, other.Bottom) - top);
    }

    /// <summary>From one pixel to another one, in any direction. Both are a part of it.</summary>
    public static ScreenArea Between(int x, int y, int otherX, int otherY) =>
        new(Math.Min(x, otherX), Math.Min(y, otherY), Math.Abs(x - otherX) + 1, Math.Abs(y - otherY) + 1);
}

/// <summary>
/// Where everything goes in the zoomed-in view next to the pointer. All sizes are real pixels and grow
/// with the display scaling, but a zoomed pixel always takes a whole number of them, so it stays sharp.
/// </summary>
/// <param name="scale">The display scaling of the screen with the pointer, 1 for 100%.</param>
public sealed class LoupeLayout(double scale)
{
    /// <summary>How many pixels of the screen it shows. Odd, so one of them is in the middle.</summary>
    public const int Columns = 25;
    public const int Rows = 15;

    private const int TextHeight = 52;
    private const int DistanceToPointer = 20;

    /// <summary>How large a zoomed pixel is.</summary>
    public int Cell { get; } = Math.Max(1, (int)Math.Round(10 * scale));

    public int Border => Scaled(1);

    public int Width => (Columns * Cell) + (2 * Border);

    public int Height => (Rows * Cell) + Scaled(TextHeight) + (2 * Border);

    public int Scaled(double size) => Math.Max(1, (int)Math.Round(size * scale));

    /// <summary>Below and right of the pointer, or on the other side where the screen ends.</summary>
    public ScreenArea Beside(int x, int y, ScreenArea screen) =>
        Beside(x, y, Width, Height, Scaled(DistanceToPointer), screen);

    /// <summary>The same for a view of any size.</summary>
    public static ScreenArea Beside(int x, int y, int width, int height, int distance, ScreenArea screen) =>
        new(
            Place(x, width, distance, screen.Left, screen.Right),
            Place(y, height, distance, screen.Top, screen.Bottom),
            width,
            height);

    private static int Place(int pointer, int size, int distance, int start, int end)
    {
        var after = pointer + distance;
        var place = after + size <= end ? after : pointer - distance - size;

        return Math.Max(start, place);
    }
}
