using System.Runtime.InteropServices;

namespace Kitbelt.Core.Processes;

/// <summary>Finds the windows of programs, and brings one to the front.</summary>
public static class ProgramWindow
{
    /// <summary>The frontmost window of each process that has one, by process number.</summary>
    internal static IReadOnlyDictionary<int, nint> All()
    {
        var windows = new Dictionary<int, nint>();

        // It goes from the front to the back.
        EnumWindows(
            (window, state) =>
            {
                const uint owner = 3;
                _ = GetWindowThreadProcessId(window, out var process);

                // A program in Windows Terminal has a hidden window, which belongs to the one of the terminal.
                var shown = GetAncestor(window, owner);

                if (IsWindowVisible(shown) && !IsCloaked(shown) && GetWindowTextLengthW(shown) > 0)
                {
                    windows.TryAdd(process, shown);
                }

                return true;
            },
            0);

        return windows;
    }

    /// <summary>Windows only allows it to the program that is in front itself.</summary>
    public static bool Show(nint window)
    {
        const int restore = 9;

        if (IsIconic(window))
        {
            ShowWindow(window, restore);
        }

        return SetForegroundWindow(window);
    }

    /// <summary>An app can keep a hidden window in this way. Those on another desktop count as shown.</summary>
    private static bool IsCloaked(nint window)
    {
        const int cloaked = 14;
        const int byApp = 1;

        return DwmGetWindowAttribute(window, cloaked, out var reason, sizeof(int)) == 0 && (reason & byApp) != 0;
    }

    private delegate bool WindowFound(nint window, nint state);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowFound found, nint state);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint window, uint kind);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLengthW(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
}
