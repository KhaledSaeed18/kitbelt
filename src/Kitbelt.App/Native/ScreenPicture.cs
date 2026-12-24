using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>A picture of all screens together, in real pixels, taken the moment it is created.</summary>
internal sealed class ScreenPicture : IScreenPicture, IDisposable
{
    private readonly nint _bitmap;
    private readonly nint _before;
    private readonly nint _pixels;

    public ScreenPicture()
    {
        const int left = 76;
        const int top = 77;
        const int width = 78;
        const int height = 79;
        Area = new ScreenArea(
            GetSystemMetrics(left), GetSystemMetrics(top), GetSystemMetrics(width), GetSystemMetrics(height));

        // A negative height puts the first line first.
        var format = new BitmapFormat
        {
            Size = Marshal.SizeOf<BitmapFormat>(),
            Width = Area.Width,
            Height = -Area.Height,
            Planes = 1,
            BitsPerPixel = 32,
        };
        var screen = GetDC(0);
        Context = CreateCompatibleDC(screen);
        _bitmap = CreateDIBSection(screen, ref format, 0, out _pixels, 0, 0);

        if (_bitmap == 0)
        {
            DeleteDC(Context);
            ReleaseDC(0, screen);
            throw new Win32Exception("There isn't enough memory for a picture of the screen.");
        }

        const uint copy = 0x00CC0020;
        _before = SelectObject(Context, _bitmap);
        var isCopied = BitBlt(Context, 0, 0, Area.Width, Area.Height, screen, Area.Left, Area.Top, copy);
        var error = Marshal.GetLastPInvokeError();
        GdiFlush();
        ReleaseDC(0, screen);

        if (!isCopied)
        {
            // Otherwise every color would be black.
            Dispose();
            throw new Win32Exception(error);
        }
    }

    /// <summary>Where the picture is on the desktop. The main screen starts at 0, 0.</summary>
    public ScreenArea Area { get; }

    /// <summary>For painting parts of the picture.</summary>
    public nint Context { get; }

    public Rgb this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Area.Width);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Area.Height);

            var pixel = Marshal.ReadInt32(_pixels + ((((nint)y * Area.Width) + x) * sizeof(int)));
            return new Rgb((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
        }
    }

    /// <summary>A part of it, line after line, with four bytes for each pixel.</summary>
    public byte[] Copy(ScreenArea area)
    {
        var line = area.Width * sizeof(int);
        var copy = new byte[line * area.Height];

        for (var y = 0; y < area.Height; y++)
        {
            var from = _pixels + ((((nint)(area.Top + y) * Area.Width) + area.Left) * sizeof(int));
            Marshal.Copy(from, copy, y * line, line);
        }

        return copy;
    }

    /// <summary>Shows other pixels in place of its own, as many as there are.</summary>
    public void Use(byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, Area.Width * Area.Height * sizeof(int));
        Marshal.Copy(pixels, 0, _pixels, pixels.Length);
    }

    public void Dispose()
    {
        SelectObject(Context, _before);
        DeleteObject(_bitmap);
        DeleteDC(Context);
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int metric);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(
        nint context, ref BitmapFormat format, uint usage, out nint pixels, nint section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint context, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(
        nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint operation);

    [DllImport("gdi32.dll")]
    private static extern bool GdiFlush();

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
