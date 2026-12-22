namespace Kitbelt.Tools.Loupe;

/// <summary>How much of the screen the loupe shows. Both are odd, so one pixel is in the middle.</summary>
/// <param name="Cell">How many pixels wide and high one pixel becomes.</param>
internal readonly record struct LoupeSize(int Columns, int Rows, int Cell)
{
    private const int WidthAtNormalScaling = 320;
    private const int HeightAtNormalScaling = 200;

    public int Width => Columns * Cell;

    public int Height => Rows * Cell;

    /// <param name="scale">The display scaling, 1 for 100%. The view grows with it, and so shows more.</param>
    public static LoupeSize For(int zoom, double scale) =>
        new(Odd(WidthAtNormalScaling * scale / zoom), Odd(HeightAtNormalScaling * scale / zoom), zoom);

    private static int Odd(double size) => ((int)(size / 2) * 2) + 1;
}
