using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kitbelt;

/// <summary>Shows a folder in the file explorer.</summary>
internal static class FolderWindow
{
    private const uint Nearest = 2;

    /// <returns>Why it didn't open, or null.</returns>
    public static string? Open(string folder)
    {
        // Never anything else that has the same name, such as a program.
        if (!Directory.Exists(folder))
        {
            return $"There is no folder {folder} anymore.";
        }

        try
        {
            OnThisScreen(() => Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose());
            return null;
        }
        catch (Win32Exception problem)
        {
            return $"{folder} can't be opened. {problem.Message}";
        }
    }

    /// <summary>
    /// Windows opens a folder where the last one was, which can be another screen than the one the user looks at. This
    /// moves a new window of the file explorer to the same place on the screen of the window in front.
    /// </summary>
    public static void OnThisScreen(Action open)
    {
        var before = All();
        var here = MonitorFromWindow(GetForegroundWindow(), Nearest);
        open();
        _ = BringTo(here, before);
    }

    private static async Task BringTo(nint here, HashSet<nint> before)
    {
        const uint keepOrder = 0x4;
        const uint notActive = 0x10;
        const int restore = 9;
        const int maximize = 3;

        for (var wait = 0; wait < 60; wait++)
        {
            await Task.Delay(50);

            if (All().Except(before).FirstOrDefault() is not (not 0 and var window))
            {
                continue;
            }

            var there = MonitorFromWindow(window, Nearest);

            if (here == there || !GetWindowRect(window, out var place) || FreeOf(here) is not { } to || FreeOf(there) is not { } from)
            {
                return;
            }

            var isMaximized = IsZoomed(window);

            if (isMaximized)
            {
                ShowWindow(window, restore);
                GetWindowRect(window, out place);
            }

            var width = Math.Min(place.Right - place.Left, to.Right - to.Left);
            var height = Math.Min(place.Bottom - place.Top, to.Bottom - to.Top);
            var left = Math.Clamp(to.Left + place.Left - from.Left, to.Left, to.Right - width);
            var top = Math.Clamp(to.Top + place.Top - from.Top, to.Top, to.Bottom - height);
            SetWindowPos(window, 0, left, top, width, height, keepOrder | notActive);

            if (isMaximized)
            {
                ShowWindow(window, maximize);
            }

            return;
        }
    }

    private static HashSet<nint> All()
    {
        var found = new HashSet<nint>();

        for (var window = FindWindowExW(0, 0, "CabinetWClass", null); window != 0; window = FindWindowExW(0, window, "CabinetWClass", null))
        {
            if (!found.Add(window))
            {
                break;
            }
        }

        // One that Windows is still making has no place yet.
        found.RemoveWhere(window => !IsWindowVisible(window));
        return found;
    }

    private static Box? FreeOf(nint screen)
    {
        var info = new ScreenInfo { Size = Marshal.SizeOf<ScreenInfo>() };
        return GetMonitorInfoW(screen, ref info) ? info.Free : null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowExW(nint parent, nint after, string kind, string? title);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Box place);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint how);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint otherwise);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(nint screen, ref ScreenInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Box
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenInfo
    {
        public int Size;
        public Box All;
        public Box Free;
        public uint Flags;
    }
}
