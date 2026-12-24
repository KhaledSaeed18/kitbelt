using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Kitbelt.Tools.Rulers;

/// <summary>One ruler, at the top or at the left edge of a screen. A click on it places a guide.</summary>
internal sealed class RulerWindow
{
    private const string ClassName = "Kitbelt.Ruler";
    private const uint Background = 0x202020;
    private const uint Foreground = 0xE0E0E0;
    private const uint PointerColor = 0x606060;

    private static readonly ConcurrentDictionary<nint, RulerWindow> All = [];

    // Windows calls these for as long as Kitbelt runs, so they must not be cleaned up.
    private static readonly WindowProcedure Procedure = Receive;
    private static readonly WindowProcedure Default = DefWindowProcW;

    private readonly RulerOverlay _overlay;
    private readonly RulerScreen _screen;
    private readonly RulerLayout _layout;
    private readonly bool _isTop;
    private readonly int _number;

    // The first pixel of the screen that is on the ruler, and the one after the last.
    private readonly int _from;
    private readonly int _to;

    private int? _pointer;
    private Guide? _dragged;
    private Guide[] _others = [];
    private int _pressedAt;
    private bool _isNew;
    private bool _hasMoved;

    public RulerWindow(RulerOverlay overlay, RulerScreen screen, bool isTop, int number)
    {
        _overlay = overlay;
        _screen = screen;
        _isTop = isTop;
        _number = number;
        _layout = new(screen.Scale);

        // The corner belongs to the ruler at the top.
        var (area, free) = (screen.Area, screen.Free);
        _from = isTop ? free.Left - area.Left : free.Top - area.Top + _layout.Thickness;
        _to = isTop ? free.Left + free.Width - area.Left : free.Top + free.Height - area.Top;

        Window = Open(ClassName, "Kitbelt ruler", 0);
        All[Window] = this;

        const uint withoutFocus = 0x10;
        const uint show = 0x40;
        const nint onTop = -1;
        SetWindowPos(
            Window, onTop, free.Left, isTop ? free.Top : free.Top + _layout.Thickness,
            isTop ? free.Width : _layout.Thickness, isTop ? _layout.Thickness : _to - _from, withoutFocus | show);
    }

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    public nint Window { get; }

    public bool IsDragging => _dragged is not null;

    public static void Register() => Register(ClassName, 0, Procedure);

    /// <summary>For windows that only have a color.</summary>
    public static void Register(string name, nint brush) => Register(name, brush, Default);

    /// <summary>A window on top of all others that never takes the focus. It has no size yet.</summary>
    public static nint Open(string className, string name, uint style)
    {
        const uint onTop = 0x8;
        const uint notInTaskbar = 0x80;
        const uint neverActive = 0x08000000;
        const uint withoutFrame = 0x80000000;

        var window = CreateWindowExW(
            onTop | notInTaskbar | neverActive | style, className, name, withoutFrame, 0, 0, 1, 1, 0, 0, 0, 0);

        return window != 0 ? window : throw new Win32Exception();
    }

    public static void Raise(nint window)
    {
        const nint onTop = -1;
        const uint onlyTheOrder = 0x1 | 0x2 | 0x10;
        SetWindowPos(window, onTop, 0, 0, 0, 0, onlyTheOrder);
    }

    public void Repaint() => InvalidateRect(Window, 0, false);

    private static void Register(string name, nint brush, WindowProcedure procedure)
    {
        var window = new WindowClass
        {
            Procedure = Marshal.GetFunctionPointerForDelegate(procedure),
            Background = brush,
            ClassName = name,
        };

        if (RegisterClassW(ref window) == 0)
        {
            throw new Win32Exception();
        }
    }

    private static nint Receive(nint window, uint message, nint wParam, nint lParam)
    {
        const uint destroyed = 0x2;

        if (message == destroyed)
        {
            All.TryRemove(window, out _);
        }

        return All.TryGetValue(window, out var ruler) && ruler.Handle(message, lParam) is { } answer
            ? answer
            : DefWindowProcW(window, message, wParam, lParam);
    }

    /// <summary>Returns null for what Windows should take care of.</summary>
    private nint? Handle(uint message, nint lParam)
    {
        // Along the ruler. While a button is held, the pointer can also be outside, before the start.
        var along = _from + (_isTop ? (short)lParam : (short)(lParam >> 16));

        switch (message)
        {
            case 0x0F: // Paint
                Paint();
                return 0;

            case 0x14: // Erase the background, which painting does.
                return 1;

            case 0x20: // The shape of the pointer
                const int leftRight = 32644;
                const int upDown = 32645;
                SetCursor(LoadCursorW(0, _isTop ? leftRight : upDown));
                return 1;

            case 0x21: // A click must not take the focus from the app below.
                const int withoutFocus = 3;
                return withoutFocus;

            case 0x200: // The pointer moved
                Move(along);
                return 0;

            case 0x201: // Left button down
                Press(along);
                return 0;

            case 0x202 when IsDragging: // Left button up
                Release();
                return 0;

            case 0x215 when IsDragging: // Another window took the pointer
                _dragged = null;
                _overlay.Keep();
                return 0;

            case 0x2A3: // The pointer left
                _pointer = null;
                Repaint();
                return 0;

            default:
                return null;
        }
    }

    private void Press(int along)
    {
        _pressedAt = along;
        _hasMoved = false;

        var guides = MyGuides();
        var found = _layout.Find([.. guides.Select(FlagOf)], along);
        _isNew = found < 0;

        if (_isNew && _overlay.Guides.Count >= Guide.Most)
        {
            return;
        }

        var dragged = _isNew ? At(along) : guides[found];
        _others = [.. _overlay.Guides.Where(guide => _isNew || guide != dragged)];
        _dragged = dragged;
        SetCapture(Window);
        _overlay.Show([.. _others, dragged]);
    }

    private void Move(int along)
    {
        if (_dragged is { } dragged)
        {
            _hasMoved |= _isNew || _layout.IsDragged(_pressedAt, along);

            // A guide that was taken at its number doesn't jump to the pointer.
            if (_hasMoved)
            {
                var moved = At(_isNew ? along : dragged.At + along - _pressedAt);
                _pressedAt = _isNew ? along : _pressedAt + moved.At - dragged.At;
                _dragged = moved;
                _overlay.Show([.. _others, moved]);
            }

            return;
        }

        _pointer = along;
        var track = new TrackPointer { Size = Marshal.SizeOf<TrackPointer>(), Flags = 2, Window = Window };
        TrackMouseEvent(ref track);
        Repaint();
    }

    private void Release()
    {
        _dragged = null;
        ReleaseCapture();

        if (!_isNew && !_hasMoved)
        {
            _overlay.Show(_others);
        }

        _overlay.Keep();
    }

    private Guide At(int along) => new(_number, _isTop, Math.Clamp(along, 0, (_isTop ? _screen.Area.Width : _screen.Area.Height) - 1));

    private Guide[] MyGuides() =>
        [.. _overlay.Guides.Where(guide => guide.Screen == _number && guide.IsUpright == _isTop).OrderBy(guide => guide.At)];

    private Flag FlagOf(Guide guide) => FlagOf(guide.At);

    private Flag FlagOf(int at)
    {
        // Wide enough for the digits of Segoe UI at this size.
        var digits = at.ToString(CultureInfo.InvariantCulture).Length;
        return RulerLayout.FlagFor(at, (int)Math.Round(((digits * 6.5) + 5) * _screen.Scale), _to);
    }

    private void Paint()
    {
        const uint copy = 0x00CC0020;
        const int withoutBackground = 1;
        const int normal = 400;
        const uint clearEdges = 5;

        var target = BeginPaint(Window, out var paint);
        int length = _to - _from, thick = _layout.Thickness;
        var (width, height) = _isTop ? (length, thick) : (thick, length);

        var context = CreateCompatibleDC(target);
        var bitmap = CreateCompatibleBitmap(target, width, height);
        var bitmapBefore = SelectObject(context, bitmap);

        // On the left the numbers are turned, because four digits don't fit across.
        var font = CreateFontW(
            -(int)Math.Round(11 * _screen.Scale), 0, _isTop ? 0 : 900, 0, normal, 0, 0, 0, 1, 0, 0, clearEdges, 0, "Segoe UI");
        var fontBefore = SelectObject(context, font);
        SetBkMode(context, withoutBackground);

        Fill(context, _from, _to, 0, thick, Background);
        var line = Math.Max(1, (int)_screen.Scale);

        foreach (var tick in _layout.Ticks(_from, _to))
        {
            Fill(context, tick.At, tick.At + 1, (int)(thick * (1 - tick.Part)), thick, Foreground);

            if (tick.HasNumber)
            {
                Write(context, tick.At, tick.At + (2 * line), Foreground);
            }
        }

        if (_pointer is { } pointer && _dragged is null)
        {
            Paint(context, pointer, PointerColor);
        }

        foreach (var guide in MyGuides())
        {
            Paint(context, guide.At, RulerOverlay.GuideColor);
        }

        if (_dragged is { } dragged)
        {
            Paint(context, dragged.At, RulerOverlay.GuideColor);
        }

        BitBlt(target, 0, 0, width, height, context, 0, 0, copy);
        SelectObject(context, fontBefore);
        SelectObject(context, bitmapBefore);
        DeleteObject(font);
        DeleteObject(bitmap);
        DeleteDC(context);
        EndPaint(Window, ref paint);
    }

    /// <summary>The number of a guide or of the pointer.</summary>
    private void Paint(nint context, int at, uint color)
    {
        const uint white = 0xFFFFFF;
        var flag = FlagOf(at);
        Fill(context, flag.Start, flag.End, 0, _layout.Thickness, color);
        Write(context, at, flag.Start + (int)Math.Round(3 * _screen.Scale), white);
    }

    private void Fill(nint context, int from, int to, int inside, int outside, uint color)
    {
        var (start, end) = (from - _from, to - _from);
        var box = _isTop ? new Box(start, inside, end, outside) : new Box(inside, start, outside, end);
        var brush = CreateSolidBrush(color);
        FillRect(context, ref box, brush);
        DeleteObject(brush);
    }

    private void Write(nint context, int number, int start, uint color)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);
        var edge = (int)Math.Round(2 * _screen.Scale);
        SetTextColor(context, color);
        GetTextExtentPoint32W(context, text, text.Length, out var size);

        // Turned letters go up from where they start.
        var (x, y) = _isTop ? (start - _from, edge) : (edge, start - _from + size.Width);
        TextOutW(context, x, y, text, text.Length);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassW(ref WindowClass window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint extendedStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint value);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(nint window, nint area, bool erase);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern nint LoadCursorW(nint instance, nint name);

    [DllImport("user32.dll")]
    private static extern nint SetCursor(nint cursor);

    [DllImport("user32.dll")]
    private static extern bool TrackMouseEvent(ref TrackPointer track);

    [DllImport("user32.dll")]
    private static extern nint BeginPaint(nint window, out PaintInfo paint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(nint window, ref PaintInfo paint);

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private record struct TextSize(int Width, int Height);

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackPointer
    {
        public int Size;
        public uint Flags;
        public nint Window;
        public uint HoverTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintInfo
    {
        public nint Context;
        public int Erase;
        public Box Area;
        public int Restore;
        public int Update;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] Reserved;
    }
}
