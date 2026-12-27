using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Tools.Breaks;

/// <summary>Reminds of a break after a time of work.</summary>
public static class BreaksTool
{
    private const string Every = "every";

    private static readonly (string Name, int Minutes)[] Times =
        [("45 minutes", 45), ("20 minutes, for your eyes", 20), ("30 minutes", 30), ("1 hour", 60), ("1 hour 30 minutes", 90), ("2 hours", 120)];

    public static BackgroundTool Tool { get; } = new()
    {
        Id = "breaks",
        Name = "Break reminders",
        Description = "A reminder to look away and stretch",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE916",
        OtherWords = ["pause", "stretch", "eye strain", "20 20 20", "rest", "health"],
        Options = [new(Every, "Remind me after", [.. Times.Select(time => time.Name)])],
        On = "Kitbelt reminds you to take a break",
        Off = "No reminders",
        Hint = "Five minutes away from the PC count as a break. During a presentation, a game or a video on the whole screen it waits. It stays on after a restart.",
        Ends = [new("Turn on")],
        ReturnsAfterStart = true,
        Start = options => new Reminder(TimeSpan.FromMinutes(Times.First(time => time.Name == options[Every]).Minutes)),
    };

    private sealed class Reminder(TimeSpan every) : IReminder
    {
        private readonly BreakTimer _timer = new(every, DateTime.UtcNow);

        public Alert? Ask() => _timer.Ask(DateTime.UtcNow, Idle(), IsBusy());

        public string Describe() => _timer.Describe(DateTime.UtcNow);

        public void Dispose()
        {
        }
    }

    /// <summary>Windows only tells how long ago the last input was, and not what it was.</summary>
    private static TimeSpan Idle()
    {
        var last = new LastInput { Size = Marshal.SizeOf<LastInput>() };

        // The counter starts again after 49 days, which the subtraction doesn't mind.
        return GetLastInputInfo(ref last) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.Time)) : TimeSpan.Zero;
    }

    private static bool IsBusy()
    {
        const int isFullScreen = 2, game = 3, presentation = 4;
        return SHQueryUserNotificationState(out var state) == 0 && state is isFullScreen or game or presentation;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInput last);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public int Size;
        public uint Time;
    }
}
