using System.ComponentModel;
using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.OnTop;

/// <summary>
/// A tool with windows above all apps. They have a thread of their own, so they follow the pointer when
/// Kitbelt is busy. All methods but <see cref="Tell"/> and <see cref="Dispose"/> are called there.
/// </summary>
internal abstract class OnTopThread : IDisposable
{
    private const uint Told = 0x8000;

    private readonly TaskCompletionSource _opened = new();
    private Thread? _thread;
    private uint _threadId;
    private IReadOnlyList<DesktopScreen> _screens = [];

    /// <summary>The highest one last.</summary>
    protected abstract IEnumerable<nint> Windows { get; }

    /// <summary>Whether the user drags something right now. Then nothing else changes.</summary>
    protected abstract bool IsDragging { get; }

    public virtual void Dispose()
    {
        const uint quit = 0x12;
        PostThreadMessageW(_threadId, quit, 0, 0);
        _thread?.Join();
    }

    /// <summary>Opens the windows, and waits until they are there. The last thing a constructor does.</summary>
    protected void Start(string name)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name };
        _thread.Start();
        _opened.Task.GetAwaiter().GetResult();
    }

    /// <summary>Leads to <see cref="Update"/>, from any thread.</summary>
    protected void Tell() => PostThreadMessageW(_threadId, Told, 0, 0);

    /// <summary>Opens all windows. Also called again after a screen came, went or changed.</summary>
    protected abstract void Open(IReadOnlyList<DesktopScreen> screens);

    /// <summary>What it shows was changed somewhere else.</summary>
    protected abstract void Update();

    protected virtual void Close()
    {
        foreach (var window in Windows.ToArray())
        {
            OnTopWindow.Close(window);
        }
    }

    private void Run()
    {
        const uint timer = 0x113;

        _threadId = GetCurrentThreadId();

        // Makes sure there is a queue before anybody writes to it.
        PeekMessageW(out _, 0, 0, 0, remove: 0);

        try
        {
            UseScreens();
            _opened.SetResult();
        }
        catch (Win32Exception problem)
        {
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
            else if (message.Kind == Told && !IsDragging)
            {
                Update();
            }
        }

        Close();
    }

    private void UseScreens()
    {
        Close();
        _screens = DesktopScreen.All();
        Open(_screens);
    }

    /// <summary>
    /// On top again, because menus and full-screen apps put themselves above. Screens can also come, go or
    /// change their scaling meanwhile.
    /// </summary>
    private void KeepOnTop()
    {
        // A screen tool shows a picture with these windows in it, and has to stay above the real ones.
        if (ScreenAiming.IsOn || IsDragging)
        {
            return;
        }

        try
        {
            if (!_screens.SequenceEqual(DesktopScreen.All()))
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
        if (OnTopWindow.IsAnyCovered(Windows.ToHashSet()))
        {
            foreach (var window in Windows)
            {
                OnTopWindow.Raise(window);
            }
        }
    }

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
