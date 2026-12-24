using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>Paints the zoomed-in view, with what a click gives below it.</summary>
internal static class LoupePainter
{
    // It lies on top of anything, so it looks the same in light and dark.
    private static readonly Rgb Background = new(32, 32, 32);
    private static readonly Rgb Edge = new(120, 120, 120);
    private static readonly Rgb Text = new(255, 255, 255);
    private static readonly Rgb SoftText = new(200, 200, 200);
    private static readonly Rgb Gap = new(209, 36, 47);
    private static readonly Rgb Black = new(0, 0, 0);

    /// <param name="place">Where to paint, counted from the start of the picture.</param>
    public static void Paint(
        nint context, ScreenPicture picture, LoupeLayout layout, ScreenArea place,
        int x, int y, ScreenResult result, string note)
    {
        var border = layout.Border;
        var zoomed = new ScreenArea(
            place.Left + border, place.Top + border,
            LoupeLayout.Columns * layout.Cell, LoupeLayout.Rows * layout.Cell);

        Fill(context, place, Edge);
        Fill(
            context,
            new ScreenArea(zoomed.Left, zoomed.Top, zoomed.Width, place.Height - (2 * border)),
            Background);
        Zoom(context, picture, layout.Cell, zoomed, x, y);
        MarkMiddle(context, layout, zoomed);
        Describe(context, layout, zoomed, result, note);
    }

    /// <summary>A sign with a name and a line below it, for tools without a zoomed-in view.</summary>
    public static void Label(nint context, LoupeLayout layout, ScreenArea place, string name, string note)
    {
        const int bold = 600;
        const int normal = 400;
        var (left, right) = (place.Left + layout.Scaled(12), place.Right - layout.Scaled(12));

        Fill(context, place, Edge);
        Fill(context, Inside(place, layout.Border), Background);
        Write(context, name, Text, layout.Scaled(13), bold, new Box(left, place.Top + layout.Scaled(5), right, place.Top + layout.Scaled(25)));
        Write(context, note, SoftText, layout.Scaled(12), normal, new Box(left, place.Top + layout.Scaled(24), right, place.Top + layout.Scaled(43)));
    }

    /// <summary>A frame around an area. It lies outside, so it covers nothing of what is measured.</summary>
    public static void MarkArea(nint context, ScreenArea area, int line)
    {
        Frame(context, area, line, line, Text);
        Frame(context, area, 2 * line, line, Black);
    }

    /// <summary>A line with a sign next to it that says how long it is.</summary>
    public static void MarkGap(nint context, LoupeLayout layout, ScreenGap gap)
    {
        const int bold = 600;
        var line = gap.Line;
        var isFlat = line.Height == 1;
        var thick = layout.Scaled(2);
        var width = layout.Scaled(10 + (8 * gap.Text.Length));
        var height = layout.Scaled(18);
        var sign = isFlat
            ? new ScreenArea(line.Left + ((line.Width - width) / 2), line.Top - height - layout.Scaled(2), width, height)
            : new ScreenArea(line.Right + layout.Scaled(4), line.Top + ((line.Height - height) / 2), width, height);

        Fill(context, isFlat ? line with { Height = thick } : line with { Width = thick }, Gap);
        Fill(context, sign, Gap);

        // The box for the text is a little wider, because a font can be wider than expected.
        Write(
            context, gap.Text, Text, layout.Scaled(12), bold,
            new Box(sign.Left + layout.Scaled(5), sign.Top, sign.Right + layout.Scaled(5), sign.Bottom));
    }

    /// <summary>Past the edge of the screen there is nothing to show, so that part stays black.</summary>
    private static void Zoom(nint context, ScreenPicture picture, int cell, ScreenArea zoomed, int x, int y)
    {
        const int keepPixels = 3;
        const uint copy = 0x00CC0020;
        var firstX = x - (LoupeLayout.Columns / 2);
        var firstY = y - (LoupeLayout.Rows / 2);
        var left = Math.Max(0, firstX);
        var top = Math.Max(0, firstY);
        var width = Math.Min(picture.Area.Width, firstX + LoupeLayout.Columns) - left;
        var height = Math.Min(picture.Area.Height, firstY + LoupeLayout.Rows) - top;

        Fill(context, zoomed, Black);
        SetStretchBltMode(context, keepPixels);
        StretchBlt(
            context,
            zoomed.Left + ((left - firstX) * cell), zoomed.Top + ((top - firstY) * cell),
            width * cell, height * cell,
            picture.Context, left, top, width, height, copy);
    }

    /// <summary>A white frame in a black one, so it can be seen on every color.</summary>
    private static void MarkMiddle(nint context, LoupeLayout layout, ScreenArea zoomed)
    {
        var line = layout.Scaled(1);
        var pixel = new ScreenArea(
            zoomed.Left + (LoupeLayout.Columns / 2 * layout.Cell),
            zoomed.Top + (LoupeLayout.Rows / 2 * layout.Cell),
            layout.Cell,
            layout.Cell);

        Frame(context, pixel, line, line, Text);
        Frame(context, pixel, 2 * line, line, Black);
    }

    private static void Describe(
        nint context, LoupeLayout layout, ScreenArea zoomed, ScreenResult result, string note)
    {
        const int bold = 600;
        const int normal = 400;
        var space = layout.Scaled(10);
        var left = zoomed.Left + space;
        var right = zoomed.Right - space;

        if (result.Color is { } color)
        {
            var size = layout.Scaled(14);
            var swatch = new ScreenArea(left, zoomed.Bottom + layout.Scaled(10), size, size);

            // The frame keeps a color visible that is like the background.
            Fill(context, swatch, Edge);
            Fill(context, Inside(swatch, layout.Border), color);
            left = swatch.Right + layout.Scaled(8);
        }

        Write(
            context, InOneLine(result), Text, layout.Scaled(13), bold,
            new Box(left, zoomed.Bottom + layout.Scaled(7), right, zoomed.Bottom + layout.Scaled(27)));
        Write(
            context, note, SoftText, layout.Scaled(12), normal,
            new Box(zoomed.Left + space, zoomed.Bottom + layout.Scaled(27), right, zoomed.Bottom + layout.Scaled(46)));
    }

    private static string InOneLine(ScreenResult result) =>
        result.Problem ?? (result.Remark is null ? result.Text : $"{result.Text}, {result.Remark}").Replace('\n', ' ').Replace('\t', ' ');

    private static void Write(nint context, string text, Rgb color, int size, int weight, Box box)
    {
        const int withoutBackground = 1;
        const uint clearType = 5;
        const uint oneLineInTheMiddle = 0x20 | 0x4;
        const uint noShortcutLetters = 0x800;
        const uint dotsWhenTooLong = 0x8000;

        // A negative height is the size of the letters, without the space around them.
        var font = CreateFontW(-size, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, clearType, 0, "Segoe UI");
        var before = SelectObject(context, font);
        SetBkMode(context, withoutBackground);
        SetTextColor(context, Number(color));
        DrawTextW(context, text, text.Length, ref box, oneLineInTheMiddle | noShortcutLetters | dotsWhenTooLong);
        SelectObject(context, before);
        DeleteObject(font);
    }

    /// <param name="distance">How far outside of the area the frame starts.</param>
    private static void Frame(nint context, ScreenArea area, int distance, int line, Rgb color)
    {
        var outside = Inside(area, -distance);

        Fill(context, outside with { Height = line }, color);
        Fill(context, outside with { Top = outside.Bottom - line, Height = line }, color);
        Fill(context, outside with { Width = line }, color);
        Fill(context, outside with { Left = outside.Right - line, Width = line }, color);
    }

    private static ScreenArea Inside(ScreenArea area, int distance) =>
        new(area.Left + distance, area.Top + distance, area.Width - (2 * distance), area.Height - (2 * distance));

    private static void Fill(nint context, ScreenArea area, Rgb color)
    {
        var box = new Box(area.Left, area.Top, area.Right, area.Bottom);
        var brush = CreateSolidBrush(Number(color));
        FillRect(context, ref box, brush);
        DeleteObject(brush);
    }

    private static uint Number(Rgb color) => (uint)(color.Red | (color.Green << 8) | (color.Blue << 16));

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(nint context, int mode);

    [DllImport("gdi32.dll")]
    private static extern bool StretchBlt(
        nint to, int x, int y, int width, int height,
        nint from, int fromX, int fromY, int fromWidth, int fromHeight, uint operation);

    [DllImport("gdi32.dll")]
    private static extern nint CreateSolidBrush(uint color);

    [DllImport("user32.dll")]
    private static extern int FillRect(nint context, ref Box box, nint brush);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(
        int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
        uint strikeOut, uint characters, uint precision, uint clipping, uint quality, uint family, string name);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint context, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(nint context, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(nint context, uint color);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(nint context, string text, int length, ref Box box, uint format);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);
}
