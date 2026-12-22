using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.Loupe;

/// <summary>
/// A window next to the pointer that shows the pixels there larger, and always as they are now. Clicks go
/// through it. It has a thread of its own, so it stays smooth when Kitbelt is busy.
/// </summary>
internal sealed class LoupeWindow : IDisposable
{
    private const int DistanceToPointer = 24;
    private const uint Copy = 0x00CC0020;

    private readonly int _zoom;
    private readonly TaskCompletionSource _opened = new();
    private readonly Thread _thread;
    private volatile bool _isOver;

    private nint _window;
    private nint _context;
    private nint _bitmap;
    private nint _before;
    private LoupeSize _size;

    /// <param name="zoom">How many times larger.</param>
    public LoupeWindow(int zoom)
    {
        _zoom = zoom;
        _thread = new Thread(Run) { IsBackground = true, Name = "Loupe" };
        _thread.Start();
        _opened.Task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _isOver = true;
        _thread.Join();
    }

    private void Run()
    {
        try
        {
            Open();
            _opened.SetResult();
        }
        catch (Win32Exception problem)
        {
            _opened.SetException(problem);
            return;
        }

        while (!_isOver)
        {
            while (PeekMessageW(out var message, 0, 0, 0, remove: 1))
            {
                DispatchMessageW(ref message);
            }

            if (ScreenAiming.IsOn)
            {
                // Screen tools have a zoomed-in view of their own, in the same place.
                const int hide = 0;
                ShowWindow(_window, hide);
            }
            else
            {
                Show();
            }

            // Waits until the screen shows the next picture. It can't when the screen is off or locked.
            if (DwmFlush() != 0)
            {
                Thread.Sleep(50);
            }
        }

        DropPicture();
        DestroyWindow(_window);
    }

    private void Open()
    {
        const uint onTop = 0x8;
        const uint clicksGoThrough = 0x20;
        const uint notInTaskbar = 0x80;
        const uint layered = 0x80000;
        const uint neverActive = 0x08000000;
        const uint withoutFrame = 0x80000000;

        _window = CreateWindowExW(
            onTop | clicksGoThrough | notInTaskbar | layered | neverActive, "Static", "Kitbelt loupe", withoutFrame,
            0, 0, 1, 1, 0, 0, 0, 0);

        if (_window == 0)
        {
            throw new Win32Exception();
        }

        const uint wholeWindow = 2;
        SetLayeredWindowAttributes(_window, 0, 255, wholeWindow);

        // Otherwise it would show itself in itself.
        const uint leftOutOfPictures = 0x11;
        SetWindowDisplayAffinity(_window, leftOutOfPictures);
    }

    private void Show()
    {
        // Fails while Windows asks for an administrator, or while the PC is locked.
        if (!GetCursorPos(out var pointer))
        {
            return;
        }

        var monitor = MonitorFromPoint(pointer, otherwise: 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

        if (!GetMonitorInfoW(monitor, ref info))
        {
            return;
        }

        var scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
        var size = LoupeSize.For(_zoom, scale);
        var line = Math.Max(1, (int)Math.Round(scale));
        var place = LoupeLayout.Beside(
            pointer.X, pointer.Y, size.Width + (2 * line), size.Height + (2 * line), (int)(DistanceToPointer * scale),
            new(info.Left, info.Top, info.Right - info.Left, info.Bottom - info.Top));

        Draw(pointer, size, place, line);
    }

    private void Draw(Point pointer, LoupeSize size, ScreenArea place, int line)
    {
        var screen = GetDC(0);
        UsePicture(screen, size, place);

        // Past the edge of the screens there is nothing, so that part stays black.
        var all = new Box(0, 0, place.Width, place.Height);
        FillRect(_context, ref all, GetStockObject(4));

        const int keepPixels = 3;
        SetStretchBltMode(_context, keepPixels);
        StretchBlt(
            _context, line, line, size.Width, size.Height,
            screen, pointer.X - (size.Columns / 2), pointer.Y - (size.Rows / 2), size.Columns, size.Rows, Copy);

        var middle = new Box(
            line + (size.Columns / 2 * size.Cell), line + (size.Rows / 2 * size.Cell),
            line + ((size.Columns / 2) + 1) * size.Cell, line + ((size.Rows / 2) + 1) * size.Cell);
        Frame(middle, line, isWhite: true);
        Frame(Larger(middle, line), line, isWhite: false);
        Frame(new(line, line, place.Width - line, place.Height - line), line, isWhite: false);

        // On top again every time, because menus and full-screen apps put themselves above it.
        const nint onTop = -1;
        const uint withoutFocus = 0x10;
        const uint show = 0x40;
        SetWindowPos(_window, onTop, place.Left, place.Top, place.Width, place.Height, withoutFocus | show);

        var target = GetDC(_window);
        BitBlt(target, 0, 0, place.Width, place.Height, _context, 0, 0, Copy);
        ReleaseDC(_window, target);
        ReleaseDC(0, screen);
    }

    /// <summary>Makes a new picture to draw on only when the size is another one.</summary>
    private void UsePicture(nint screen, LoupeSize size, ScreenArea place)
    {
        if (size == _size)
        {
            return;
        }

        DropPicture();
        _context = CreateCompatibleDC(screen);
        _bitmap = CreateCompatibleBitmap(screen, place.Width, place.Height);
        _before = SelectObject(_context, _bitmap);
        _size = size;
    }

    private void DropPicture()
    {
        if (_context != 0)
        {
            SelectObject(_context, _before);
            DeleteObject(_bitmap);
            DeleteDC(_context);
            _context = 0;
        }
    }

    /// <summary>Lies outside of the box.</summary>
    private void Frame(Box box, int line, bool isWhite)
    {
        const int white = 0;
        const int black = 4;
        var brush = GetStockObject(isWhite ? white : black);
        var around = Larger(box, line);

        Box[] sides =
        [
            around with { Bottom = box.Top }, around with { Top = box.Bottom },
            around with { Right = box.Left }, around with { Left = box.Right },
        ];

        for (var side = 0; side < sides.Length; side++)
        {
            FillRect(_context, ref sides[side], brush);
        }
    }

    private static Box Larger(Box box, int line) =>
        new(box.Left - line, box.Top - line, box.Right + line, box.Bottom + line);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint extendedStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint value);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(nint window, uint how);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Message message);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint otherwise);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint context);

    [DllImport("user32.dll")]
    private static extern int FillRect(nint context, ref Box box, nint brush);

    [DllImport("gdi32.dll")]
    private static extern nint GetStockObject(int item);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(nint context, int mode);

    [DllImport("gdi32.dll")]
    private static extern bool StretchBlt(
        nint to, int x, int y, int width, int height,
        nint from, int fromX, int fromY, int fromWidth, int fromHeight, uint operation);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint operation);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint context);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleBitmap(nint context, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint context, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint context);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Point(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public Point Point;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public Box WorkArea;
        public uint Flags;
    }
}
