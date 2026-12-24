using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <param name="Picture">All screens.</param>
/// <param name="Area">The part that was marked, for tools that take one.</param>
/// <param name="Scale">The display scaling there.</param>
internal readonly record struct Chosen(ScreenResult Result, ScreenPicture Picture, ScreenArea? Area, double Scale);

/// <param name="Note">What to say about it.</param>
internal readonly record struct Picked(ScreenResult Result, string Note);

/// <summary>
/// A still picture of all screens, on top of everything, to aim at a pixel with the zoomed-in view. One
/// window covers all screens, and everything in it is counted in real pixels, whatever their scaling is.
/// </summary>
internal sealed class ScreenOverlay
{
    private const string ClassName = "Kitbelt.Screen";
    private const uint ShowResultFor = 1200;

    // How far the pointer moves before it is a drag and not a click, at 100% scaling.
    private const int DragDistance = 4;

    // Windows calls it for as long as the app runs, so it has to stay in memory.
    private static readonly WindowProcedure Procedure = Receive;
    private static bool _registered;

    // There is only ever one.
    private static ScreenOverlay? _open;

    private readonly ScreenPicture _picture;
    private readonly Func<ScreenSpot, ScreenResult> _read;
    private readonly Func<Chosen, Task<Picked>> _pick;
    private readonly ScreenAim _aim;
    private readonly IReadOnlyList<FoundWindow> _windows;
    private readonly ConcurrentDictionary<nint, IReadOnlyList<ScreenPart>> _parts = [];
    private readonly nint _window;
    private readonly nint _previous;

    // For tools that show the screen in other ways: the ways, and the pixels as they were.
    private readonly IReadOnlyList<ScreenView> _views;
    private readonly byte[] _pixels;
    private int _view;

    private int _x;
    private int _y;
    private ScreenResult _result;
    private string _note;
    private First? _start;
    private bool _isStartedByKey;
    private ScreenArea _screen;
    private bool _isSecondPress;
    private double _scale = 1;
    private LoupeLayout _layout = new(1);
    private ScreenArea _loupe;
    private bool _pressed;
    private bool _picked;

    private ScreenOverlay(
        ScreenPicture picture, ScreenAim aim, Func<ScreenSpot, ScreenResult> read, Func<Chosen, Task<Picked>> pick, string note,
        IReadOnlyList<ScreenView> views)
    {
        _aim = aim;
        _views = views;
        _pixels = aim == ScreenAim.View ? picture.Copy(picture.Area with { Left = 0, Top = 0 }) : [];
        _windows = aim is ScreenAim.AreaOrWindow or ScreenAim.Part ? WindowAreas.Find(picture.Area) : [];
        _picture = picture;
        _read = read;
        _pick = pick;
        _note = note;
        _previous = GetForegroundWindow();

        GetCursorPos(out var pointer);
        _result = Aim(pointer.X - picture.Area.Left, pointer.Y - picture.Area.Top);

        if (aim == ScreenAim.View)
        {
            // Before the window is there, so the usual colors don't flash up.
            Use(0);
        }

        Register();

        const uint onTopAndNotInTaskbar = 0x8 | 0x80;
        const uint withoutFrame = 0x80000000;
        _window = CreateWindowExW(
            onTopAndNotInTaskbar, ClassName, "Kitbelt screen", withoutFrame,
            picture.Area.Left, picture.Area.Top, picture.Area.Width, picture.Area.Height, 0, 0, 0, 0);

        if (_window == 0)
        {
            throw new Win32Exception();
        }

        if (aim == ScreenAim.Part)
        {
            foreach (var window in _windows)
            {
                // Each by itself, because an app that hangs would hold up the others.
                Task.Run(() => ReadParts(window));
            }
        }
    }

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    /// <summary>Lets the user aim at a pixel, until a click, Enter or Esc.</summary>
    /// <param name="aim">Whether it takes one pixel or two.</param>
    /// <param name="read">What is at a pixel.</param>
    /// <param name="pick">Called for what was chosen. The picture is there only until it first waits.</param>
    /// <param name="note">What to say while the user aims.</param>
    /// <param name="views">The ways to show the screen, for <see cref="ScreenAim.View"/>.</param>
    public static void Open(
        ScreenAim aim, Func<ScreenSpot, ScreenResult> read, Func<Chosen, Task<Picked>> pick, string note,
        IReadOnlyList<ScreenView> views)
    {
        // The last result may still be on screen.
        _open?.Close();

        var picture = new ScreenPicture();

        try
        {
            _open = new ScreenOverlay(picture, aim, read, pick, note, views);
            ScreenAiming.IsOn = true;
        }
        catch
        {
            picture.Dispose();
            throw;
        }

        const int show = 5;
        ShowWindow(_open._window, show);
        SetForegroundWindow(_open._window);
    }

    private static void Register()
    {
        if (_registered)
        {
            return;
        }

        const int cross = 32515;
        var window = new WindowClass
        {
            Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
            Cursor = LoadCursorW(0, cross),
            ClassName = ClassName,
        };

        _registered = RegisterClassW(ref window) != 0 ? true : throw new Win32Exception();
    }

    private static nint Receive(nint window, uint message, nint wParam, nint lParam) =>
        _open is { } open && open._window == window && open.Handle(message, wParam, lParam)
            ? 0
            : DefWindowProcW(window, message, wParam, lParam);

    /// <summary>Returns false for what Windows should take care of.</summary>
    private bool Handle(uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case Message.Paint:
                Paint();
                return true;

            // Paint covers everything, so nothing has to be cleared before.
            case Message.EraseBackground:
            // The window covers screens with different scaling and must not change its size.
            case Message.ScalingChanged:
                return true;

            case Message.PartsRead when !_picked:
                MoveTo(_x, _y);
                return true;

            case Message.Timer:
            case Message.ScreensChanged:
                Close();
                return true;

            // The user went somewhere else, such as with Alt+Tab.
            case Message.Activate when (wParam & 0xFFFF) == 0:
                Leave();
                return true;

            case Message.KeyDown:
                KeyDown((int)wParam, isRepeat: (lParam & (1 << 30)) != 0);
                return true;

            case Message.MouseMove when !_picked:
                MoveTo((short)lParam, (short)(lParam >> 16));
                return true;

            case Message.Cursor when _aim == ScreenAim.View:
                const int arrow = 32512;
                SetCursor(LoadCursorW(0, arrow));
                return true;

            case Message.LeftDown when _aim == ScreenAim.View:
                _pressed = true;
                return true;

            // The click that opened the tool may only end here, and doesn't count.
            case Message.LeftUp when _aim == ScreenAim.View:
                if (_pressed)
                {
                    Use(_view + 1);
                }

                _pressed = false;
                return true;

            case Message.LeftDown when !_picked:
                _pressed = true;
                SetCapture(_window);
                MoveTo((short)lParam, (short)(lParam >> 16));
                _isSecondPress = _start is not null;
                Begin();
                return true;

            // Only when the button is released, so the app below never sees half a click.
            case Message.LeftUp when _pressed:
                _pressed = false;
                ReleaseCapture();
                MoveTo((short)lParam, (short)(lParam >> 16));

                // After a click on the first pixel, the next one is on the other.
                if (!TakesTwo || _aim == ScreenAim.AreaOrWindow || _isSecondPress || IsDragged())
                {
                    Pick();
                }

                return true;

            case Message.RightUp when !_picked:
                Cancel();
                return true;

            default:
                return false;
        }
    }

    private void KeyDown(int key, bool isRepeat)
    {
        const int enter = 0x0D;
        const int escape = 0x1B;
        const int space = 0x20;

        switch (key)
        {
            case escape:
                Cancel();
                break;

            case > '0' and <= '9' when _aim == ScreenAim.View && key - '1' < _views.Count:
                Use(key - '1');
                break;
            case 0x27 or 0x28 when _aim == ScreenAim.View:
            case enter or space when _aim == ScreenAim.View && !isRepeat:
                Use(_view + 1);
                break;
            case 0x25 or 0x26 when _aim == ScreenAim.View:
                Use(_view - 1);
                break;
            case not escape when _aim == ScreenAim.View:
                break;

            // The Enter that opened the tool may still be held down.
            case space when !isRepeat && !_picked && _aim == ScreenAim.AreaOrWindow && _start is null:
                _isStartedByKey = true;
                Begin();
                break;
            case enter when !isRepeat && !_picked && TakesTwo && _aim != ScreenAim.AreaOrWindow && _start is null:
                Begin();
                break;
            case enter when !isRepeat && !_picked:
                Pick();
                break;

            case 0x25:
                MovePointer(-1, 0);
                break;
            case 0x26:
                MovePointer(0, -1);
                break;
            case 0x27:
                MovePointer(1, 0);
                break;
            case 0x28:
                MovePointer(0, 1);
                break;
        }
    }

    /// <summary>Shows the whole screen in another way. After the last one comes the first.</summary>
    private void Use(int view)
    {
        _view = (view + _views.Count) % _views.Count;
        _picture.Use(_views[_view].Change?.Invoke(_pixels) ?? _pixels);

        if (_window != 0)
        {
            Repaint(_picture.Area with { Left = 0, Top = 0 });
        }
    }

    /// <summary>
    /// The sign with the name of the view, at the top of the screen with the pointer. It goes to the bottom when
    /// the pointer comes close, so it never hides what the user looks at.
    /// </summary>
    private ScreenArea SignPlace()
    {
        var (width, height, space) = (_layout.Scaled(340), _layout.Scaled(48), _layout.Scaled(24));
        var top = _y - _screen.Top < _screen.Height / 4 ? _screen.Bottom - height - (3 * space) : _screen.Top + space;
        return new(_screen.Left + ((_screen.Width - width) / 2), top, width, height);
    }

    /// <summary>The arrow keys are for aiming at a single pixel.</summary>
    private void MovePointer(int x, int y)
    {
        if (!_picked)
        {
            SetCursorPos(_picture.Area.Left + _x + x, _picture.Area.Top + _y + y);
        }
    }

    private void MoveTo(int x, int y)
    {
        var before = (_loupe, Marked: MarkedPart());
        _result = Aim(x, y);
        Repaint(before._loupe);
        Repaint(_loupe);

        // A window can be as large as the screen, and mostly stays the same.
        if (MarkedPart() is var marked && marked != before.Marked)
        {
            Repaint(before.Marked);
            Repaint(marked);
        }
    }

    /// <summary>Keeps the first pixel, for tools that take two.</summary>
    private void Begin()
    {
        if (TakesTwo && _start is null)
        {
            _start = new(_x, _y, _scale);
            MoveTo(_x, _y);
        }
    }

    private bool TakesTwo => _aim is ScreenAim.TwoPixels or ScreenAim.Area or ScreenAim.AreaOrWindow;

    private bool IsDragged() =>
        _start is { } start && Math.Max(Math.Abs(_x - start.X), Math.Abs(_y - start.Y)) >= _layout.Scaled(DragDistance);

    private ScreenArea? Marked() =>
        _aim == ScreenAim.Part ? _result.Marked :
        _start is { } start && (_aim == ScreenAim.Area || (_aim == ScreenAim.AreaOrWindow && (_isStartedByKey || _isSecondPress || IsDragged())))
            ? ScreenArea.Between(start.X, start.Y, _x, _y)
            : WindowThere();

    /// <summary>The highest window at the pointer, or else that screen. Null for tools that don't take windows.</summary>
    private ScreenArea? WindowThere()
    {
        if (_aim != ScreenAim.AreaOrWindow)
        {
            return null;
        }

        return HighestThere()?.Area ?? _screen;
    }

    private FoundWindow? HighestThere()
    {
        foreach (var window in _windows)
        {
            if (window.Area.Contains(_x, _y))
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>Null while the window is still being read.</summary>
    private IReadOnlyList<ScreenPart>? PartsThere() =>
        HighestThere() is { } window ? _parts.GetValueOrDefault(window.Handle) : [];

    private async Task ReadParts(FoundWindow window)
    {
        // Browsers describe a page only after someone asked for it once.
        const int untilTheyAnswer = 400;

        for (var round = 1; round <= 2; round++)
        {
            var parts = PartReader.Read(window, _picture.Area);

            // What the first one found stays when the window is gone by now.
            if (parts.Count > 0 || round == 1)
            {
                _parts[window.Handle] = parts;
                PostMessageW(_window, Message.PartsRead, 0, 0);
            }

            await Task.Delay(untilTheyAnswer);
        }
    }

    /// <summary>What the frame around the area takes. Empty when there is none.</summary>
    private ScreenArea MarkedPart()
    {
        // The other corner can be on a screen with a different scaling.
        var frame = 2 * new LoupeLayout(_start?.Scale ?? _scale).Scaled(1);

        if (Marked() is not { } area)
        {
            return default;
        }

        if (_aim == ScreenAim.Part && _result.Gaps.Count > 0)
        {
            // The texts next to the lines need some more space.
            area = _result.Gaps.Aggregate(area, (all, gap) => all.With(gap.Line));
            frame = _layout.Scaled(80);
        }

        return new(area.Left - frame, area.Top - frame, area.Width + (2 * frame), area.Height + (2 * frame));
    }

    /// <summary>Reads the pixel and puts the zoomed-in view next to it, in the size for that screen.</summary>
    private ScreenResult Aim(int x, int y)
    {
        var all = _picture.Area;
        _x = Math.Clamp(x, 0, all.Width - 1);
        _y = Math.Clamp(y, 0, all.Height - 1);

        const uint nearest = 2;
        const int effective = 0;
        var monitor = MonitorFromPoint(new Point(all.Left + _x, all.Top + _y), nearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfoW(monitor, ref info);
        var dpi = GetDpiForMonitor(monitor, effective, out var found, out _) == 0 ? found : 96;

        // Everything in the window is counted from the start of the picture.
        _screen = new ScreenArea(
            info.Left - all.Left, info.Top - all.Top, info.Right - info.Left, info.Bottom - info.Top);
        _scale = dpi / 96.0;
        _layout = new LoupeLayout(_scale);
        _loupe = _aim == ScreenAim.View ? SignPlace() : _layout.Beside(_x, _y, _screen);

        if (_aim == ScreenAim.Part)
        {
            return _read(new ScreenSpot(_picture, _x, _y) { Parts = PartsThere(), Window = HighestThere()?.Area, Scale = _scale });
        }

        var marked = Marked();
        var isWindow = marked is not null && marked == WindowThere();

        return _read(new ScreenSpot(_picture, _x, _y)
        {
            First = _start is { } start && !isWindow ? (start.X, start.Y) : null,
            Window = isWindow ? marked : null,
            Scale = _start?.Scale ?? _scale,
        });
    }

    private async void Pick()
    {
        _picked = true;
        _note = "One moment";
        var picking = _pick(new(_result, _picture, Marked(), _start?.Scale ?? _scale));

        // Only the zoomed-in view stays for a moment, so the screen can be used again at once.
        SetWindowRgn(
            _window, CreateRectRgn(_loupe.Left, _loupe.Top, _loupe.Right, _loupe.Bottom), redraw: true);
        Repaint(_loupe);
        SetForegroundWindow(_previous);

        (_result, _note) = await picking;

        // Another tool may have been opened in the meantime.
        if (_open == this)
        {
            Repaint(_loupe);
            SetTimer(_window, 1, ShowResultFor, 0);
        }
    }

    private void Cancel()
    {
        Close();
        SetForegroundWindow(_previous);
    }

    /// <summary>After a click the result stays a moment longer, whatever the user does next.</summary>
    private void Leave()
    {
        if (!_picked)
        {
            // Windows is still busy with the change, so close right after it.
            PostMessageW(_window, Message.Timer, 0, 0);
        }
    }

    private void Close()
    {
        if (_open != this)
        {
            return;
        }

        _open = null;
        ScreenAiming.IsOn = false;
        DestroyWindow(_window);
        _picture.Dispose();
    }

    private void Repaint(ScreenArea area)
    {
        var box = new Box(area.Left, area.Top, area.Right, area.Bottom);
        InvalidateRect(_window, ref box, erase: false);
    }

    /// <summary>Puts everything together out of sight first, so nothing flickers.</summary>
    private void Paint()
    {
        const uint copy = 0x00CC0020;
        var screen = BeginPaint(_window, out var paint);
        var box = paint.Box;
        int width = box.Right - box.Left, height = box.Bottom - box.Top;

        if (width > 0 && height > 0)
        {
            var context = CreateCompatibleDC(screen);
            var bitmap = CreateCompatibleBitmap(screen, width, height);
            var before = SelectObject(context, bitmap);

            SetViewportOrgEx(context, -box.Left, -box.Top, 0);
            BitBlt(context, box.Left, box.Top, width, height, _picture.Context, box.Left, box.Top, copy);

            if (Marked() is { } area)
            {
                LoupePainter.MarkArea(context, area, new LoupeLayout(_start?.Scale ?? _scale).Scaled(1));

                foreach (var gap in _result.Gaps)
                {
                    LoupePainter.MarkGap(context, _layout, gap);
                }
            }

            if (_aim == ScreenAim.View)
            {
                LoupePainter.Label(
                    context, _layout, _loupe, $"{_view + 1}  {_views[_view].Name}",
                    $"Click for the next one, or press 1 to {_views.Count}. Esc to close");
            }
            else
            {
                LoupePainter.Paint(context, _picture, _layout, _loupe, _x, _y, _result, _aim is ScreenAim.Area or ScreenAim.TwoPixels && _start is null ? "Esc to cancel" : _note);
            }

            BitBlt(screen, box.Left, box.Top, width, height, context, box.Left, box.Top, copy);

            SelectObject(context, before);
            DeleteObject(bitmap);
            DeleteDC(context);
        }

        EndPaint(_window, ref paint);
    }

    /// <summary>The first pixel of two, with the display scaling there.</summary>
    private readonly record struct First(int X, int Y, double Scale);

    private static class Message
    {
        public const uint Activate = 0x0006;
        public const uint Paint = 0x000F;
        public const uint EraseBackground = 0x0014;
        public const uint Cursor = 0x0020;
        public const uint ScreensChanged = 0x007E;
        public const uint KeyDown = 0x0100;
        public const uint Timer = 0x0113;
        public const uint MouseMove = 0x0200;
        public const uint LeftDown = 0x0201;
        public const uint LeftUp = 0x0202;
        public const uint RightUp = 0x0205;
        public const uint ScalingChanged = 0x02E0;
        public const uint PartsRead = 0x8001;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassW(ref WindowClass window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(
        uint extendedStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint value);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint SetTimer(nint window, nint id, uint milliseconds, nint procedure);

    [DllImport("user32.dll")]
    private static extern nint LoadCursorW(nint instance, nint name);

    [DllImport("user32.dll")]
    private static extern nint SetCursor(nint cursor);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint otherwise);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(nint window, nint region, bool redraw);

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(nint window, ref Box box, bool erase);

    [DllImport("user32.dll")]
    private static extern nint BeginPaint(nint window, out PaintInfo paint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(nint window, ref PaintInfo paint);

    [DllImport("gdi32.dll")]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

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

    [DllImport("gdi32.dll")]
    private static extern bool SetViewportOrgEx(nint context, int x, int y, nint before);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint operation);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Point(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintInfo
    {
        public nint Context;
        public int Erase;
        public Box Box;
        public int Restore;
        public int Update;
        public long Reserved1;
        public long Reserved2;
        public long Reserved3;
        public long Reserved4;
    }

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
}
