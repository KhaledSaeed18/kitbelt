using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <param name="Handle">What Windows calls it.</param>
internal readonly record struct FoundWindow(nint Handle, ScreenArea Area);

/// <summary>Finds where the windows of other apps are.</summary>
internal static class WindowAreas
{
    /// <param name="all">The part of the desktop with all screens.</param>
    /// <returns>The highest one first, counted from the start of <paramref name="all"/>, and without what is off screen.</returns>
    public static IReadOnlyList<FoundWindow> Find(ScreenArea all)
    {
        var found = new List<FoundWindow>();

        EnumWindows(
            (window, _) =>
            {
                if (IsSeen(window) && AreaOf(window, all) is { } area)
                {
                    found.Add(new(window, area));
                }

                return true;
            },
            0);

        return found;
    }

    /// <summary>The window that would come to the front if this one went away, or null when there is none.</summary>
    public static nint? FindBelow(nint window)
    {
        const uint next = 2;
        const int extendedStyle = -20;

        // Small helpers of other apps, which never have the focus.
        const long isTool = 0x80;
        const long isNeverActive = 0x08000000;

        while ((window = GetWindow(window, next)) != 0)
        {
            if (IsSeen(window) && (GetWindowLongPtrW(window, extendedStyle) & (isTool | isNeverActive)) == 0 && GetWindowTextLengthW(window) > 0)
            {
                return window;
            }
        }

        return null;
    }

    private static bool IsSeen(nint window)
    {
        const int extendedStyle = -20;
        const long clicksGoThrough = 0x20;
        const int cloaked = 14;

        if (!IsWindowVisible(window) || IsIconic(window) || (GetWindowLongPtrW(window, extendedStyle) & clicksGoThrough) != 0)
        {
            return false;
        }

        // Kitbelt isn't in the picture either.
        GetWindowThreadProcessId(window, out var process);

        // Windows keeps some windows that nobody sees, such as those on another desktop.
        return process != Environment.ProcessId
            && (DwmGetWindowAttribute(window, cloaked, out int isCloaked, sizeof(int)) != 0 || isCloaked == 0)
            && !IsDesktop(window);
    }

    /// <summary>The desktop covers all screens at once, and nobody means that.</summary>
    private static bool IsDesktop(nint window)
    {
        var name = new char[64];
        var length = GetClassNameW(window, name, name.Length);
        return name.AsSpan(0, length) is "Progman" or "WorkerW";
    }

    private static ScreenArea? AreaOf(nint window, ScreenArea all)
    {
        // Without the invisible edge for resizing.
        const int withoutShadow = 9;

        if (DwmGetWindowAttribute(window, withoutShadow, out Box box, Marshal.SizeOf<Box>()) != 0)
        {
            return null;
        }

        var left = Math.Max(box.Left, all.Left);
        var top = Math.Max(box.Top, all.Top);
        var width = Math.Min(box.Right, all.Right) - left;
        var height = Math.Min(box.Bottom, all.Bottom) - top;

        return width > 1 && height > 1 ? new(left - all.Left, top - all.Top, width, height) : null;
    }

    private delegate bool WindowFound(nint window, nint value);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowFound found, nint value);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLengthW(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint window, int index);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint window, [Out] char[] name, int length);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out Box value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom);
}
