using System.Runtime.InteropServices;

namespace Kitbelt.Tools.OnTop;

/// <summary>What a small window is drawn on. It is shown all at once, so nothing flickers.</summary>
/// <remarks>Windows writes colors as blue, green, red.</remarks>
internal sealed class Canvas : IDisposable
{
    private readonly nint _target;
    private readonly nint _context;
    private readonly nint _bitmap;
    private readonly nint _bitmapBefore;
    private readonly nint _font;
    private readonly nint _fontBefore;

    /// <param name="target">What Windows gives for painting the window.</param>
    /// <param name="scale">The display scaling, 1 for 100%. The letters grow with it.</param>
    /// <param name="isTurned">Whether the letters go up instead of to the right.</param>
    public Canvas(nint target, int width, int height, double scale, bool isTurned = false)
    {
        const int withoutBackground = 1;
        const int normal = 400;
        const uint clearEdges = 5;

        (_target, Width, Height) = (target, width, height);
        _context = CreateCompatibleDC(target);
        _bitmap = CreateCompatibleBitmap(target, width, height);
        _bitmapBefore = SelectObject(_context, _bitmap);
        _font = CreateFontW(
            -(int)Math.Round(11 * scale), 0, isTurned ? 900 : 0, 0, normal, 0, 0, 0, 1, 0, 0, clearEdges, 0, "Segoe UI");
        _fontBefore = SelectObject(_context, _font);
        SetBkMode(_context, withoutBackground);
    }

    public int Width { get; }

    public int Height { get; }

    public void Fill(int left, int top, int right, int bottom, uint color)
    {
        var box = new Box(left, top, right, bottom);
        var brush = CreateSolidBrush(color);
        FillRect(_context, ref box, brush);
        DeleteObject(brush);
    }

    public int WidthOf(string text)
    {
        GetTextExtentPoint32W(_context, text, text.Length, out var size);
        return size.Width;
    }

    public void Write(string text, int x, int y, uint color)
    {
        SetTextColor(_context, color);
        TextOutW(_context, x, y, text, text.Length);
    }

    /// <summary>Shows it.</summary>
    public void Dispose()
    {
        const uint copy = 0x00CC0020;
        BitBlt(_target, 0, 0, Width, Height, _context, 0, 0, copy);

        SelectObject(_context, _fontBefore);
        SelectObject(_context, _bitmapBefore);
        DeleteObject(_font);
        DeleteObject(_bitmap);
        DeleteDC(_context);
    }

    [DllImport("user32.dll")]
    private static extern int FillRect(nint context, ref Box box, nint brush);

    [DllImport("gdi32.dll")]
    private static extern nint CreateSolidBrush(uint color);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint operation);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleBitmap(nint context, int width, int height);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(
        int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
        uint strikeOut, uint characters, uint precision, uint clipping, uint quality, uint family, string name);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint context, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(nint context, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(nint context, uint color);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetTextExtentPoint32W(nint context, string text, int length, out TextSize size);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool TextOutW(nint context, int x, int y, string text, int length);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private record struct TextSize(int Width, int Height);
}
