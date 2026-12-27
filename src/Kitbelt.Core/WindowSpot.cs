namespace Kitbelt.Core;

/// <summary>Where the window was last, in pixels.</summary>
/// <param name="Scale">The display scaling it had there, such as 1.5.</param>
/// <param name="IsMaximized">The place is then the one it comes back to.</param>
public sealed record WindowSpot(int Left, int Top, int Width, int Height, double Scale, bool IsMaximized = false)
{
    // Windows draws an invisible edge around a window for resizing it, which may be outside of the screen.
    private const int Edge = 16;

    /// <summary>The same place, moved and made smaller as far as needed, so all of it is on the screen.</summary>
    /// <param name="free">The part of the screen without the taskbar.</param>
    /// <param name="scale">The display scaling of that screen now.</param>
    public ScreenArea On(ScreenArea free, double scale)
    {
        var factor = Scale is > 0.5 and < 10 ? scale / Scale : 1;
        var width = Fit(Width, free.Width);
        var height = Fit(Height, free.Height);
        return new(Move(Left, width, free.Left, free.Right), Move(Top, height, free.Top, free.Bottom), width, height);

        int Fit(int size, int room) => Math.Clamp((int)Math.Round(size * factor), 1, room + (2 * Edge));

        static int Move(int at, int size, int start, int end) => Math.Clamp(at, start - Edge, Math.Max(start - Edge, end + Edge - size));
    }
}
