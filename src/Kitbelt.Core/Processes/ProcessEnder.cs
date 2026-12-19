using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Kitbelt.Core.Processes;

public enum EndResult
{
    Ended,

    /// <summary>It ended on its own before.</summary>
    AlreadyGone,

    /// <summary>It was asked to close, but still runs. It may be asking whether to save something.</summary>
    StillRunning,

    /// <summary>Windows doesn't allow it.</summary>
    Denied,
}

/// <summary>Ends a process. Others that it started keep running.</summary>
public static class ProcessEnder
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Asks a program with a window to close, as its close button does, and waits a moment. Programs
    /// without a window can't be asked, so they end at once.
    /// </summary>
    public static EndResult Close(RunningProcess process) => End(process, ask: true);

    /// <summary>Ends it without asking. What it hasn't saved is lost.</summary>
    public static EndResult Stop(RunningProcess process) => End(process, ask: false);

    private static EndResult End(RunningProcess running, bool ask)
    {
        const int terminate = 0x1;
        const int readBasics = 0x1000;
        const int wait = 0x100000;
        const int accessDenied = 5;

        // While it is open, Windows can't give its number to a new process.
        using var process = OpenProcess(terminate | readBasics | wait, false, running.Id);

        if (process.IsInvalid)
        {
            return Marshal.GetLastPInvokeError() == accessDenied ? EndResult.Denied : EndResult.AlreadyGone;
        }

        if (!IsSame(process, running) || HasEnded(process, TimeSpan.Zero))
        {
            return EndResult.AlreadyGone;
        }

        if (ask && AskToClose(running.Id))
        {
            return HasEnded(process, Patience) ? EndResult.Ended : EndResult.StillRunning;
        }

        if (!TerminateProcess(process, 1) && !HasEnded(process, TimeSpan.Zero))
        {
            return EndResult.Denied;
        }

        return HasEnded(process, Patience) ? EndResult.Ended : EndResult.StillRunning;
    }

    /// <summary>Windows uses numbers again, so the number alone could mean another process by now.</summary>
    private static bool IsSame(SafeProcessHandle process, RunningProcess running) =>
        GetProcessTimes(process, out var started, out _, out _, out _)
        && DateTime.FromFileTimeUtc(started) == running.Started;

    private static bool HasEnded(SafeProcessHandle process, TimeSpan patience) =>
        WaitForSingleObject(process, (uint)patience.TotalMilliseconds) switch
        {
            0 => true,
            uint.MaxValue => throw new Win32Exception(),
            _ => false,
        };

    /// <summary>Returns false when there is no window to close.</summary>
    private static bool AskToClose(int id)
    {
        const int owner = 4;
        const uint close = 0x10;

        var asked = false;
        var desktop = GetShellWindow();

        EnumWindows(
            (window, _) =>
            {
                GetWindowThreadProcessId(window, out var process);

                // Closing the desktop would ask whether to shut down Windows.
                if (process == id && window != desktop && IsWindowVisible(window) && GetWindow(window, owner) == 0)
                {
                    asked |= PostMessage(window, close, 0, 0);
                }

                return true;
            },
            0);

        return asked;
    }

    private delegate bool WindowCallback(nint window, nint extra);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int id);

    [DllImport("kernel32.dll")]
    private static extern bool GetProcessTimes(
        SafeProcessHandle process, out long started, out long ended, out long kernel, out long user);

    [DllImport("kernel32.dll")]
    private static extern bool TerminateProcess(SafeProcessHandle process, uint code);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, nint extra);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, int relation);

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint window, uint message, nint first, nint second);
}
