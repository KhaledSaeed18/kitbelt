using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.Rulers;

/// <summary>
/// Puts the rulers and the guides on all screens. Every guide is a window of its own, one pixel wide, that
/// clicks go through, so nothing covers the whole screen. All of it has a thread of its own, so a guide
/// follows the pointer when Kitbelt is busy.
/// </summary>
internal sealed class RulerOverlay : IDisposable
{
    private const string LineClass = "Kitbelt.Guide";

    // The same color as in the numbers on the ruler, as Windows writes it: blue, green, red.
    public const uint GuideColor = 0x7E00E6;

    private static readonly Lock Registering = new();
    private static bool _isRegistered;

    private readonly BackgroundText _text;
    private readonly bool _hasRulers;
    private readonly TaskCompletionSource _opened = new();
    private readonly Thread _thread;
    private readonly Dictionary<Guide, nint> _lines = [];
    private readonly List<RulerWindow> _rulers = [];
    private uint _threadId;
    private IReadOnlyList<RulerScreen> _screens = [];
    private IReadOnlyList<Guide> _guides = [];

    public RulerOverlay(BackgroundText text, bool hasRulers)
    {
        _text = text;
        _hasRulers = hasRulers;
        _thread = new Thread(Run) { IsBackground = true, Name = "Rulers" };
        _thread.Start();
        _opened.Task.GetAwaiter().GetResult();
    }

    /// <summary>All guides. While one is dragged, it is already where the pointer is.</summary>
    public IReadOnlyList<Guide> Guides => _guides;

    public void Dispose()
    {
        const uint quit = 0x12;
        PostThreadMessageW(_threadId, quit, 0, 0);
        _thread.Join();
    }

    /// <summary>Shows the guides somewhere else, and doesn't keep that yet.</summary>
    public void Show(IReadOnlyList<Guide> guides)
    {
        _guides = guides;
        ShowLines();

        foreach (var ruler in _rulers)
        {
            ruler.Repaint();
        }
    }

    public void Keep()
    {
        // Two at the same place are one now.
        Show(_guides.Distinct().ToArray());
        _text.Use(Guide.Write(_guides));
    }

    private void Run()
    {
        const uint changed = 0x8000;
        const uint timer = 0x113;

        _threadId = GetCurrentThreadId();

        // Makes sure there is a queue before anybody writes to it.
        PeekMessageW(out _, 0, 0, 0, remove: 0);

        void Tell() => PostThreadMessageW(_threadId, changed, 0, 0);
        _text.Changed += Tell;

        try
        {
            Register();
            _guides = Guide.Read(_text.Value);
            UseScreens();
            _opened.SetResult();
        }
        catch (Win32Exception problem)
        {
            _text.Changed -= Tell;
            Close();
            _opened.SetException(problem);
            return;
        }

        const uint twiceASecond = 500;
        SetTimer(0, 0, twiceASecond, 0);

        while (GetMessageW(out var message, 0, 0, 0) > 0)
        {
            if (message.Window != 0)
            {
                DispatchMessageW(ref message);
            }
            else if (message.Kind == timer)
            {
                KeepOnTop();
            }
            else if (message.Kind == changed && !_rulers.Any(ruler => ruler.IsDragging))
            {
                Show(Guide.Read(_text.Value));
            }
        }

        _text.Changed -= Tell;
        Close();
    }

    /// <summary>
    /// On top again, because menus and full-screen apps put themselves above. Screens can also come, go or
    /// change their scaling meanwhile.
    /// </summary>
    private void KeepOnTop()
    {
        // A screen tool shows a picture with the rulers in it, and has to stay above the real ones.
        if (ScreenAiming.IsOn || _rulers.Any(ruler => ruler.IsDragging))
        {
            return;
        }

        try
        {
            if (!_screens.SequenceEqual(RulerScreen.All()))
            {
                UseScreens();
            }
        }
        catch (Win32Exception)
        {
            // Not possible right now, such as while the PC is locked. The next time tries again.
            _screens = [];
        }

        // Raising them all the time would cost far more than looking.
        HashSet<nint> windows = [.. _lines.Values, .. _rulers.Select(ruler => ruler.Window)];

        if (IsAnyCovered(windows))
        {
            foreach (var window in _lines.Values.Concat(_rulers.Select(ruler => ruler.Window)))
            {
                RulerWindow.Raise(window);
            }
        }
    }

    /// <summary>Whether a window of another program is above any of these.</summary>
    private static bool IsAnyCovered(HashSet<nint> windows)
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

    private void UseScreens()
    {
        Close();
        _screens = RulerScreen.All();

        // The rulers come last, so their numbers are above the lines.
        ShowLines();

        foreach (var (number, screen) in _hasRulers ? _screens.Index() : [])
        {
            _rulers.Add(new(this, screen, isTop: true, number + 1));
            _rulers.Add(new(this, screen, isTop: false, number + 1));
        }
    }

    private void ShowLines()
    {
        // A line that isn't needed any more becomes the one that is, so nothing flickers while one is dragged.
        var spare = new Stack<nint>();

        foreach (var (guide, window) in _lines.ToArray())
        {
            if (!_guides.Contains(guide))
            {
                _lines.Remove(guide);
                spare.Push(window);
            }
        }

        foreach (var guide in _guides)
        {
            if (!_lines.ContainsKey(guide) && PlaceOf(guide) is { } place)
            {
                var window = _lines[guide] = spare.Count > 0 ? spare.Pop() : OpenLine();
                const uint withoutFocusAndOrder = 0x10 | 0x4;
                const uint show = 0x40;
                SetWindowPos(window, 0, place.Left, place.Top, place.Width, place.Height, withoutFocusAndOrder | show);
            }
        }

        foreach (var window in spare)
        {
            RulerWindow.DestroyWindow(window);
        }
    }

    /// <summary>Null for a screen that isn't there now, or a place outside of it. The guide itself stays.</summary>
    private ScreenArea? PlaceOf(Guide guide)
    {
        if (guide.Screen > _screens.Count)
        {
            return null;
        }

        var area = _screens[guide.Screen - 1].Area;

        return guide.IsUpright
            ? guide.At < area.Width ? new(area.Left + guide.At, area.Top, 1, area.Height) : null
            : guide.At < area.Height ? new(area.Left, area.Top + guide.At, area.Width, 1) : null;
    }

    private static nint OpenLine()
    {
        const uint clicksGoThrough = 0x20;
        const uint layered = 0x80000;

        // Clicks only reach another program when the window is layered too.
        var window = RulerWindow.Open(LineClass, "Kitbelt guide", clicksGoThrough | layered);
        const uint wholeWindow = 2;
        SetLayeredWindowAttributes(window, 0, 255, wholeWindow);
        return window;
    }

    private void Close()
    {
        foreach (var window in _lines.Values.Concat(_rulers.Select(ruler => ruler.Window)))
        {
            RulerWindow.DestroyWindow(window);
        }

        _lines.Clear();
        _rulers.Clear();
    }

    private static void Register()
    {
        lock (Registering)
        {
            if (!_isRegistered)
            {
                RulerWindow.Register(LineClass, CreateSolidBrush(GuideColor));
                RulerWindow.Register();
                _isRegistered = true;
            }
        }
    }

    [DllImport("gdi32.dll")]
    private static extern nint CreateSolidBrush(uint color);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetTopWindow(nint parent);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern nint SetTimer(nint window, nint id, uint milliseconds, nint procedure);

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Message message, nint window, uint first, uint last);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Message message);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint thread, uint message, nint wParam, nint lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
    }
}
