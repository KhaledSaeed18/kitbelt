using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.OnTop;

/// <param name="Free">The part without the taskbar.</param>
/// <param name="Scale">The display scaling, 1 for 100%.</param>
internal readonly record struct DesktopScreen(ScreenArea Area, ScreenArea Free, double Scale)
{
    /// <summary>The main screen first, then the others from left to right, so each one keeps its number.</summary>
    public static IReadOnlyList<DesktopScreen> All()
    {
        var found = new List<(bool IsMain, DesktopScreen Screen)>();

        EnumDisplayMonitors(
            0, 0,
            (monitor, _, _, _) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

                if (GetMonitorInfoW(monitor, ref info))
                {
                    var scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
                    found.Add(((info.Flags & 1) != 0, new(info.All.ToArea(), info.Free.ToArea(), scale)));
                }

                return true;
            },
            0);

        return
        [
            .. found.OrderByDescending(entry => entry.IsMain)
                .ThenBy(entry => entry.Screen.Area.Left)
                .ThenBy(entry => entry.Screen.Area.Top)
                .Select(entry => entry.Screen),
        ];
    }

    private delegate bool MonitorFound(nint monitor, nint context, nint area, nint value);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorFound found, nint value);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Box(int Left, int Top, int Right, int Bottom)
    {
        public readonly ScreenArea ToArea() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Box All;
        public Box Free;
        public uint Flags;
    }
}
