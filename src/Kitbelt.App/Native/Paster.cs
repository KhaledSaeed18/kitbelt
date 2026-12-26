using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>Pastes into the app the user was in before Kitbelt.</summary>
internal static class Paster
{
    private const ushort Control = 0x11;
    private const ushort V = 0x56;

    // Enter, Shift, Ctrl, Alt, the space bar and both Windows keys.
    private static readonly int[] Keys = [0x0D, 0x10, 0x11, 0x12, 0x20, 0x5B, 0x5C];

    private static readonly TimeSpan WaitFor = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(15);

    // The app gives the focus back to its own box first.
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(80);

    /// <summary>Goes back to that app and presses Ctrl+V there.</summary>
    /// <returns>Why it only got copied, or null when it is pasted.</returns>
    public static async Task<string?> Paste()
    {
        if (WindowAreas.FindBelow(MainWindow.Handle) is not { } target)
        {
            return "Copied. There is no other window to paste into.";
        }

        if (IsOutOfReach(target))
        {
            return "Copied. That app runs as administrator, so press Ctrl+V there yourself.";
        }

        // A key that is still down would go on in the other app. Enter could send a message there.
        if (!await Until(() => Keys.All(key => GetAsyncKeyState(key) >= 0)))
        {
            return "Copied.";
        }

        MainWindow.GiveBack(target);

        if (!await Until(() => GetForegroundWindow() == target))
        {
            return "Copied. Press Ctrl+V to paste it.";
        }

        await Task.Delay(Settle);

        // Another window may have come up in the meantime, and it isn't meant for that one.
        if (GetForegroundWindow() != target)
        {
            return "Copied. Press Ctrl+V to paste it.";
        }

        Input[] presses = [Press(Control), Press(V), Press(V, isUp: true), Press(Control, isUp: true)];
        return SendInput((uint)presses.Length, presses, Marshal.SizeOf<Input>()) == presses.Length ? null : "Copied. Press Ctrl+V to paste it.";
    }

    private static async Task<bool> Until(Func<bool> isDone)
    {
        var watch = Stopwatch.StartNew();

        while (!isDone())
        {
            if (watch.Elapsed > WaitFor)
            {
                return false;
            }

            await Task.Delay(LookEvery);
        }

        return true;
    }

    /// <summary>Windows drops keys for an app with more rights, without a word.</summary>
    private static bool IsOutOfReach(nint window)
    {
        const uint queryLimited = 0x1000;
        const uint query = 0x8;
        const int elevation = 20;

        GetWindowThreadProcessId(window, out var id);
        var process = OpenProcess(queryLimited, false, id);

        if (process == 0)
        {
            return true;
        }

        try
        {
            if (!OpenProcessToken(process, query, out var token))
            {
                return true;
            }

            var isKnown = GetTokenInformation(token, elevation, out var isElevated, sizeof(int), out _);
            CloseHandle(token);
            return !isKnown || (isElevated != 0 && !Environment.IsPrivilegedProcess);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static Input Press(ushort key, bool isUp = false) => new() { Kind = 1, Key = key, Flags = isUp ? 2u : 0 };

    /// <summary>A key for Windows. The space at the end is for a mouse, which is larger.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)]
        public uint Kind;

        [FieldOffset(8)]
        public ushort Key;

        [FieldOffset(12)]
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool isInherited, int process);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("advapi32.dll")]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32.dll")]
    private static extern bool GetTokenInformation(nint token, int kind, out int value, int size, out int needed);
}
