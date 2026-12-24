using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.OnTop;

/// <summary>A small window above all apps that takes the pointer, and never the focus.</summary>
internal abstract class OnTopWindow
{
    /// <summary>Of guides and other things Kitbelt puts on the screen, as Windows writes it: blue, green, red.</summary>
    public const uint MarkColor = 0x7E00E6;

    private const nint OnTop = -1;
    private const uint WithoutFocus = 0x10;

    private static readonly ConcurrentDictionary<nint, OnTopWindow> All = [];
    private static readonly HashSet<string> Registered = [];

    // Windows calls these for as long as Kitbelt runs, so they must not be cleaned up.
    private static readonly WindowProcedure Procedure = Receive;
    private static readonly WindowProcedure Default = DefWindowProcW;

    protected OnTopWindow(string className, string name)
    {
        Handle = Open(className, name, 0, 0, Procedure);
        All[Handle] = this;
    }

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    /// <summary>What Windows calls it.</summary>
    public nint Handle { get; }

    /// <summary>The shape of the pointer above it, one of those of Windows.</summary>
    protected abstract int Pointer { get; }

    /// <summary>A window that only has a color or a picture, and that clicks go through.</summary>
    public static nint OpenClear(string className, string name, uint color = 0)
    {
        const uint clicksGoThrough = 0x20;
        const uint layered = 0x80000;

        // Clicks only reach another program when the window is layered too.
        return Open(className, name, clicksGoThrough | layered, color, Default);
    }

    /// <summary>A clear window is only seen once it has a picture or its color.</summary>
    public static void ShowColor(nint window)
    {
        const uint wholeWindow = 2;
        SetLayeredWindowAttributes(window, 0, 255, wholeWindow);
    }

    public static void Place(nint window, ScreenArea area)
    {
        const uint show = 0x40;
        const uint sameOrder = 0x4;
        SetWindowPos(window, 0, area.Left, area.Top, area.Width, area.Height, WithoutFocus | sameOrder | show);
    }

    public static void Raise(nint window)
    {
        const uint sameSizeAndPlace = 0x1 | 0x2;
        SetWindowPos(window, OnTop, 0, 0, 0, 0, WithoutFocus | sameSizeAndPlace);
    }

    /// <summary>Whether a window of another program is above any of these.</summary>
    public static bool IsAnyCovered(IReadOnlySet<nint> windows)
    {
        const uint next = 2;
        var left = windows.Count;

        for (var window = GetTopWindow(0); window != 0 && left > 0; window = GetWindow(window, next))
        {
            if (windows.Contains(window))
            {
                left--;
            }
            else if (IsWindowVisible(window)
                && GetWindowThreadProcessId(window, out var process) != 0 && process != Environment.ProcessId)
            {
                return true;
            }
        }

        return false;
    }

    public void Repaint() => InvalidateRect(Handle, 0, false);

    [DllImport("user32.dll", EntryPoint = "DestroyWindow")]
    public static extern bool Close(nint window);

    protected abstract void Paint(nint context);

    /// <summary>The pointer moved, or a button was pressed. The place is inside the window, or outside while it is held.</summary>
    protected abstract void Move(int x, int y);

    protected abstract void Press(int x, int y);

    protected abstract void Release();

    /// <summary>Another window took the pointer while the button was held.</summary>
    protected abstract void Lose();

    protected virtual void Leave()
    {
    }

    /// <summary>Gets the pointer also outside of the window, until <see cref="LetGo"/>.</summary>
    protected void Hold() => SetCapture(Handle);

    protected static void LetGo() => ReleaseCapture();

    /// <summary>Where the pointer is on the desktop, for a window that moves along with it.</summary>
    protected static (int X, int Y) PointerPlace() => GetCursorPos(out var place) ? (place.X, place.Y) : (0, 0);

    /// <summary>Asks for one call of <see cref="Leave"/>.</summary>
    protected void WatchLeaving()
    {
        var track = new TrackPointer { Size = Marshal.SizeOf<TrackPointer>(), Flags = 2, Window = Handle };
        TrackMouseEvent(ref track);
    }

    /// <summary>It has no size yet.</summary>
    private static nint Open(string className, string name, uint style, uint color, WindowProcedure procedure)
    {
        const uint onTop = 0x8;
        const uint notInTaskbar = 0x80;
        const uint neverActive = 0x08000000;
        const uint withoutFrame = 0x80000000;

        Register(className, color, procedure);
        var window = CreateWindowExW(
            onTop | notInTaskbar | neverActive | style, className, name, withoutFrame, 0, 0, 1, 1, 0, 0, 0, 0);

        return window != 0 ? window : throw new Win32Exception();
    }

    private static void Register(string name, uint color, WindowProcedure procedure)
    {
        lock (Registered)
        {
            if (Registered.Contains(name))
            {
                return;
            }

            var window = new WindowClass
            {
                Procedure = Marshal.GetFunctionPointerForDelegate(procedure),
                Background = CreateSolidBrush(color),
                ClassName = name,
            };

            if (RegisterClassW(ref window) == 0)
            {
                throw new Win32Exception();
            }

            Registered.Add(name);
        }
    }

    private static nint Receive(nint window, uint message, nint wParam, nint lParam)
    {
        const uint destroyed = 0x2;

        if (message == destroyed)
        {
            All.TryRemove(window, out _);
        }

        return All.TryGetValue(window, out var open) && open.Answer(message, lParam) is { } answer
            ? answer
            : DefWindowProcW(window, message, wParam, lParam);
    }

    /// <summary>Returns null for what Windows should take care of.</summary>
    private nint? Answer(uint message, nint lParam)
    {
        var (x, y) = ((short)lParam, (short)(lParam >> 16));

        switch (message)
        {
            case 0x0F: // Paint
                var context = BeginPaint(Handle, out var paint);
                Paint(context);
                EndPaint(Handle, ref paint);
                return 0;

            case 0x14: // Erase the background, which painting does.
                return 1;

            case 0x20: // The shape of the pointer
                SetCursor(LoadCursorW(0, Pointer));
                return 1;

            case 0x21: // A click must not take the focus from the app below.
                const int withoutFocus = 3;
                return withoutFocus;

            case 0x200:
                Move(x, y);
                return 0;

            case 0x201: // The left button is down.
                Press(x, y);
                return 0;

            case 0x202: // The left button is up again.
                Release();
                return 0;

            case 0x215:
                Lose();
                return 0;

            case 0x2A3:
                Leave();
                return 0;

            default:
                return null;
        }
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
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetTopWindow(nint parent);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(nint window, nint area, bool erase);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point place);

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

    [DllImport("gdi32.dll")]
    private static extern nint CreateSolidBrush(uint color);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Point(int X, int Y);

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
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Restore;
        public int Update;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] Reserved;
    }
}
