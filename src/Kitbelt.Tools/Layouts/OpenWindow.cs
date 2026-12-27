using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.Layouts;

internal enum WindowState
{
    Normal,
    Maximized,
    Minimized,
}

/// <summary>A window of an app that the user can see or bring back from the taskbar.</summary>
/// <param name="Program">The file name of its program, such as Code.exe.</param>
/// <param name="StaysInFront">Whether it is above all others, also when another one is used.</param>
internal sealed record OpenWindow(nint Handle, string Title, string Program, bool StaysInFront, WindowState State)
{
    private const int ExtendedStyle = -20;
    private const int AccessDenied = 5;

    private const uint KeepSize = 0x1;
    private const uint KeepPlace = 0x2;
    private const uint KeepOrder = 0x4;
    private const uint NotActive = 0x10;
    private const uint KeepOwnerOrder = 0x200;

    /// <summary>The one in front comes first. Kitbelt's own windows aren't in it.</summary>
    public static IReadOnlyList<OpenWindow> All()
    {
        var found = new List<OpenWindow>();

        EnumWindows(
            (window, _) =>
            {
                if (IsForUser(window))
                {
                    GetWindowThreadProcessId(window, out var process);

                    if (process != Environment.ProcessId && TitleOf(window) is { } title)
                    {
                        const long top = 0x8;
                        found.Add(new(window, title, ProgramOf(process), (GetWindowLongPtrW(window, ExtendedStyle) & top) != 0, StateOf(window)));
                    }
                }

                return true;
            },
            0);

        return found;
    }

    /// <summary>
    /// What it covers on the desktop, without the invisible edge for resizing. For one that is maximized or
    /// minimized it is the place it comes back to, and there Windows only knows it with the edge.
    /// </summary>
    public ScreenArea? Area
    {
        get
        {
            if (State == WindowState.Normal)
            {
                return FrameOf(Handle)?.ToArea();
            }

            var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
            return GetWindowPlacement(Handle, ref placement) ? placement.Normal.ToArea() : null;
        }
    }

    /// <summary>What the user sees of it now, to find out on which screen it is.</summary>
    public ScreenArea? Seen => State == WindowState.Minimized ? Area : FrameOf(Handle)?.ToArea();

    /// <returns>Why that isn't possible, or null when it is done.</returns>
    public string? KeepInFront(bool isWanted)
    {
        const nint top = -1;
        const nint notTop = -2;

        if (Objection() is { } problem)
        {
            return problem;
        }

        return SetWindowPos(Handle, isWanted ? top : notTop, 0, 0, 0, 0, KeepSize | KeepPlace | NotActive | KeepOwnerOrder) ? null : Refusal();
    }

    /// <param name="place">An <see cref="Area"/> of a window with the same state.</param>
    /// <inheritdoc cref="KeepInFront"/>
    public string? MoveTo(ScreenArea place, WindowState state = WindowState.Normal)
    {
        const int withoutFocus = 4;
        const int maximize = 3;
        const int minimize = 7;

        if (Objection() is { } problem)
        {
            return problem;
        }

        if (IsZoomed(Handle) || IsIconic(Handle))
        {
            ShowWindow(Handle, withoutFocus);
        }

        // On a screen with another scaling Windows changes the size once it is there, so it can take a second time.
        for (var turn = 0; turn < 3 && (state != WindowState.Normal || FrameOf(Handle)?.ToArea() != place); turn++)
        {
            var edge = state == WindowState.Normal ? EdgeOf(Handle) : default;
            var all = new Box(place.Left - edge.Left, place.Top - edge.Top, place.Right + edge.Right, place.Bottom + edge.Bottom);

            if (!Set(all, place))
            {
                return Refusal();
            }
        }

        if (state != WindowState.Normal)
        {
            ShowWindow(Handle, state == WindowState.Maximized ? maximize : minimize);
        }

        return null;
    }

    /// <summary>
    /// Moves it. An older app that Windows enlarges by itself counts in pixels of its own, and next to a screen with
    /// another scaling Windows would take the real ones for those.
    /// </summary>
    /// <param name="place">What the user sees of it, which tells on which screen it is.</param>
    private bool Set(Box all, ScreenArea place)
    {
        const uint nearest = 2;
        var middle = new Spot(place.Left + (place.Width / 2), place.Top + (place.Height / 2));
        var screen = MonitorFromPoint(middle, nearest);
        var real = ScreenBox(screen);
        var before = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(Handle));

        try
        {
            var own = ScreenBox(screen);

            if (own != real && real.Right > real.Left)
            {
                var scale = (own.Right - own.Left) / (double)(real.Right - real.Left);
                int X(int at) => own.Left + (int)Math.Round((at - real.Left) * scale);
                int Y(int at) => own.Top + (int)Math.Round((at - real.Top) * scale);
                all = new(X(all.Left), Y(all.Top), X(all.Right), Y(all.Bottom));
            }

            return SetWindowPos(Handle, 0, all.Left, all.Top, all.Right - all.Left, all.Bottom - all.Top, KeepOrder | NotActive | KeepOwnerOrder);
        }
        finally
        {
            SetThreadDpiAwarenessContext(before);
        }
    }

    private static Box ScreenBox(nint screen)
    {
        var info = new ScreenInfo { Size = Marshal.SizeOf<ScreenInfo>() };
        return GetMonitorInfoW(screen, ref info) ? info.All : default;
    }

    private string? Objection() =>
        !IsWindow(Handle) ? $"{Title} is closed."
        // Asking it to move would make Kitbelt wait too.
        : IsHungAppWindow(Handle) ? $"{Title} doesn't respond right now."
        : null;

    private string Refusal() => Marshal.GetLastPInvokeError() == AccessDenied
        ? $"Windows doesn't let Kitbelt change {Title}, because it runs as administrator."
        : $"{Title} can't be changed.";

    private static bool IsForUser(nint window)
    {
        const uint owner = 4;
        const long tool = 0x80;
        const long neverActive = 0x08000000;
        const long inTaskbar = 0x40000;

        if (!IsWindowVisible(window) || IsCloaked(window))
        {
            return false;
        }

        var style = GetWindowLongPtrW(window, ExtendedStyle);
        return (style & inTaskbar) != 0 || ((style & (tool | neverActive)) == 0 && GetWindow(window, owner) == 0);
    }

    /// <summary>Such as one on another desktop, or a Store app that sleeps.</summary>
    private static bool IsCloaked(nint window)
    {
        const int cloaked = 14;
        return DwmGetWindowAttribute(window, cloaked, out int reason, sizeof(int)) == 0 && reason != 0;
    }

    private static string? TitleOf(nint window)
    {
        var text = new char[256];
        var title = new string(text, 0, GetWindowTextW(window, text, text.Length)).Trim();

        // The desktop is a window too.
        return title.Length == 0 || title == "Program Manager" ? null : title;
    }

    private static WindowState StateOf(nint window) =>
        IsIconic(window) ? WindowState.Minimized : IsZoomed(window) ? WindowState.Maximized : WindowState.Normal;

    private static string ProgramOf(int process)
    {
        const uint onlyName = 0x1000;
        var handle = OpenProcess(onlyName, false, process);

        if (handle == 0)
        {
            return "";
        }

        try
        {
            var path = new char[1024];
            var length = path.Length;
            return QueryFullProcessImageNameW(handle, 0, path, ref length) ? Path.GetFileName(new string(path, 0, length)) : "";
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static Box? FrameOf(nint window)
    {
        const int withoutShadow = 9;
        return DwmGetWindowAttribute(window, withoutShadow, out Box frame, Marshal.SizeOf<Box>()) == 0 ? frame : null;
    }

    /// <summary>How much wider the window is than what the user sees of it.</summary>
    private static Box EdgeOf(nint window) =>
        FrameOf(window) is { } frame && GetWindowRect(window, out var all)
            ? new(frame.Left - all.Left, frame.Top - all.Top, all.Right - frame.Right, all.Bottom - frame.Bottom)
            : default;

    private delegate bool WindowFound(nint window, nint state);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowFound found, nint state);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(nint window, [Out] char[] text, int length);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint window, int index);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Box area);

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(nint window, ref Placement placement);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint after, int left, int top, int width, int height, uint how);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out Box value, int size);

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool isInherited, int process);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(nint process, uint how, [Out] char[] path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom)
    {
        public readonly ScreenArea ToArea() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Spot point, uint how);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint screen, ref ScreenInfo info);

    [DllImport("user32.dll")]
    private static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Spot(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenInfo
    {
        public int Size;
        public Box All;
        public Box Free;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length;
        public uint Flags;
        public uint Show;
        public long Minimized;
        public long Maximized;
        public Box Normal;
    }
}
