using System.Runtime.InteropServices;

namespace Kitbelt.Native;

/// <summary>
/// Puts a text on the clipboard for a moment, and then what was there before. Neither of them gets into the history
/// of Windows. All of it has to be called on one thread, which also has to answer Windows meanwhile.
/// </summary>
internal sealed class ClipboardKeeper(nint window)
{
    private const uint UnicodeText = 13;

    // A copied video or a huge table would take a long time. Then it stays as it is, and nothing is pasted.
    private const long MostBytes = 64 * 1024 * 1024;

    // Tells clipboard histories to leave it alone.
    private static readonly uint NotForHistory = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");

    private readonly List<(uint Format, byte[] Data)> _before = [];
    private uint _number;

    /// <summary>The text that is copied now, or null.</summary>
    public string? Text { get; private set; }

    /// <summary>Remembers what is on the clipboard.</summary>
    /// <returns>Whether that worked, so that it can be put back.</returns>
    public bool Remember()
    {
        if (!Open())
        {
            return false;
        }

        try
        {
            long size = 0;

            for (var format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
            {
                // Windows makes these from the others again. They aren't memory that can be copied.
                if (format is 2 or 3 or 9 or 14 or (>= 0x80 and <= 0x8E) or (>= 0x200 and <= 0x3FF))
                {
                    continue;
                }

                if (IsOfApp(format))
                {
                    continue;
                }

                if (GetClipboardData(format) is var data && data == 0 || Read(data) is not { } bytes)
                {
                    continue;
                }

                if ((size += bytes.Length) > MostBytes)
                {
                    return false;
                }

                _before.Add((format, bytes));

                if (format == UnicodeText)
                {
                    Text = MemoryMarshal.Cast<byte, char>(bytes).ToString().Split('\0')[0];
                }
            }

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    public bool Set(string text)
    {
        var isDone = Write([(UnicodeText, MemoryMarshal.AsBytes($"{text}\0".AsSpan()).ToArray()), (NotForHistory, new byte[4])]);
        _number = GetClipboardSequenceNumber();
        return isDone;
    }

    /// <summary>Puts back what was there, unless somebody copied something else in the meantime.</summary>
    public void Restore()
    {
        if (GetClipboardSequenceNumber() == _number)
        {
            Write(_before.Any(entry => entry.Format == NotForHistory) || _before.Count == 0 ? _before : [.. _before, (NotForHistory, new byte[4])]);
        }
    }

    private bool Write(IReadOnlyList<(uint Format, byte[] Data)> all)
    {
        if (!Open())
        {
            return false;
        }

        try
        {
            EmptyClipboard();

            foreach (var (format, data) in all)
            {
                const uint movable = 2;
                var memory = GlobalAlloc(movable, (nuint)Math.Max(1, data.Length));
                Marshal.Copy(data, 0, GlobalLock(memory), data.Length);
                GlobalUnlock(memory);

                // From here on it belongs to Windows.
                if (SetClipboardData(format, memory) == 0)
                {
                    GlobalFree(memory);
                    return false;
                }
            }

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>These only have a meaning while the app that copied is still in charge of the clipboard.</summary>
    private static bool IsOfApp(uint format)
    {
        var name = new char[64];
        return name.AsSpan(0, GetClipboardFormatNameW(format, name, name.Length)) is "DataObject" or "Ole Private Data";
    }

    private bool Open()
    {
        // Most apps need it only for a moment.
        for (var tries = 0; tries < 10; tries++)
        {
            if (OpenClipboard(window))
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return false;
    }

    private static byte[]? Read(nint memory)
    {
        var start = GlobalLock(memory);

        if (start == 0)
        {
            return null;
        }

        try
        {
            var size = GlobalSize(memory);

            if (size > MostBytes)
            {
                return new byte[MostBytes + 1];
            }

            var bytes = new byte[(int)size];
            Marshal.Copy(start, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            GlobalUnlock(memory);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint window);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);

    [DllImport("user32.dll")]
    private static extern nint SetClipboardData(uint format, nint memory);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormatW(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClipboardFormatNameW(uint format, [Out] char[] name, int length);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalAlloc(uint how, nuint size);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalFree(nint memory);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern long GlobalSize(nint memory);
}
