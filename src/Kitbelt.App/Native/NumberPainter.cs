using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>Draws the digits for the numbers on a screenshot.</summary>
internal static class NumberPainter
{
    /// <returns>A square, line after line: how much of each pixel the digits cover, up to 255.</returns>
    public static byte[] Draw(int number, int size)
    {
        var format = new BitmapFormat
        {
            Size = Marshal.SizeOf<BitmapFormat>(),
            Width = size,
            Height = -size,
            Planes = 1,
            BitsPerPixel = 32,
        };
        var context = CreateCompatibleDC(0);
        var bitmap = CreateDIBSection(context, ref format, 0, out var pixels, 0, 0);

        if (bitmap == 0)
        {
            DeleteDC(context);
            throw new Win32Exception("There isn't enough memory for the number.");
        }

        const int bold = 600;
        const uint grayEdges = 4;
        const int withoutBackground = 1;
        const uint white = 0xFFFFFF;
        const uint inTheMiddle = 0x20 | 0x4 | 0x1;

        // Three digits need smaller letters to fit into the circle.
        var text = $"{number}";
        var height = size * (text.Length < 3 ? 62 : 46) / 100;
        var font = CreateFontW(-height, 0, 0, 0, bold, 0, 0, 0, 1, 0, 0, grayEdges, 0, "Segoe UI");
        var bitmapBefore = SelectObject(context, bitmap);
        var fontBefore = SelectObject(context, font);
        var box = new Box(0, 0, size, size);

        SetBkMode(context, withoutBackground);
        SetTextColor(context, white);
        DrawTextW(context, text, text.Length, ref box, inTheMiddle);
        GdiFlush();

        // It was black before, so any of the three colors says how much of the white is there.
        var drawn = new byte[size * size * sizeof(int)];
        Marshal.Copy(pixels, drawn, 0, drawn.Length);

        SelectObject(context, fontBefore);
        SelectObject(context, bitmapBefore);
        DeleteObject(font);
        DeleteObject(bitmap);
        DeleteDC(context);

        return [.. Enumerable.Range(0, size * size).Select(at => drawn[at * sizeof(int)])];
    }

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(
        nint context, ref BitmapFormat format, uint usage, out nint pixels, nint section, uint offset);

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

    [DllImport("gdi32.dll")]
    private static extern bool GdiFlush();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(nint context, string text, int length, ref Box box, uint format);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapFormat
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitsPerPixel;
        public int Compression;
        public int ImageSize;
        public int HorizontalResolution;
        public int VerticalResolution;
        public int ColorsUsed;
        public int ColorsImportant;
    }
}
