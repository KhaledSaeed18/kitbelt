using System.Collections;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Kitbelt.Tools.Recorder;

/// <summary>
/// Starts a command in a window of its own, and lets Windows tell about each process that comes from it. It ends
/// nothing, and what it started goes on when Kitbelt quits.
/// </summary>
internal sealed class RecordingJob
{
    private const int NewProcess = 6;
    private const int ProcessEnded = 7;
    private const int ProcessCrashed = 8;
    private const int NothingLeft = 4;

    private readonly Lock _lock = new();
    private readonly List<RecordedProcess> _all = [];
    private readonly Dictionary<int, (nint Handle, int At)> _running = [];
    private readonly nint _port;

    // Handles stay open until the end, so that no number is used again in the meantime.
    private readonly nint _job;
    private readonly nint _inner;

    /// <param name="isShown">Whether it gets a window. Tests go without.</param>
    /// <exception cref="Win32Exception">Windows can't start it.</exception>
    public RecordingJob(string program, string arguments, string folder, IReadOnlyDictionary<string, string> variables, bool isShown)
    {
        _port = CreateIoCompletionPort(-1, 0, 0, 1);
        _job = CreateJobObjectW(0, 0);
        _inner = CreateJobObjectW(0, 0);

        var port = new Port { Key = 1, Where = _port };
        const int tellThere = 7;
        Check(_port != 0 && _job != 0 && _inner != 0 && SetInformationJobObject(_job, tellThere, ref port, Marshal.SizeOf<Port>()));

        // Git Bash starts its children outside of a job whenever that is allowed, and some programs fail when it isn't. So
        // there are two: the inner one lets them go, and the outer one, which tells about them, doesn't.
        var limits = new byte[144];
        const int limitFlags = 16;
        const int mayLeave = 0x800;
        const int allLimits = 9;
        BitConverter.TryWriteBytes(limits.AsSpan(limitFlags), mayLeave);
        Check(SetInformationJobObject(_inner, allLimits, limits, limits.Length));

        const uint waiting = 0x4;
        const uint newWindow = 0x10;
        const uint noWindow = 0x08000000;
        const uint wideVariables = 0x400;
        var how = waiting | wideVariables | (isShown ? newWindow : noWindow);
        var look = new Look { Size = Marshal.SizeOf<Look>() };

        Check(CreateProcessW(
            program, new StringBuilder($"\"{program}\" {arguments}"), 0, 0, false, how, Variables(variables), folder, ref look, out var started));

        // It waits, so that nothing runs before it is in both.
        var isIn = AssignProcessToJobObject(_job, started.Process) && AssignProcessToJobObject(_inner, started.Process);
        var problem = Marshal.GetLastPInvokeError();

        if (isIn)
        {
            Root = started.Id;
            new Thread(Listen) { IsBackground = true, Name = "Run recorder", Priority = ThreadPriority.AboveNormal }.Start();
            ResumeThread(started.Thread);
        }
        else
        {
            TerminateProcess(started.Process, 1);
        }

        CloseHandle(started.Thread);
        CloseHandle(started.Process);

        if (!isIn)
        {
            throw new Win32Exception(problem);
        }
    }

    /// <summary>The number of the process that was started here.</summary>
    public int Root { get; }

    /// <summary>All processes until now, in the order they started.</summary>
    public IReadOnlyList<RecordedProcess> Processes()
    {
        lock (_lock)
        {
            // Those that still run have worked on since the last time.
            foreach (var (handle, at) in _running.Values)
            {
                _all[at] = Measured(_all[at], handle, isOver: false);
            }

            return [.. _all];
        }
    }

    private static void Check(bool isDone)
    {
        if (!isDone)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    private void Listen()
    {
        while (GetQueuedCompletionStatus(_port, out var message, out _, out var number, uint.MaxValue))
        {
            lock (_lock)
            {
                switch (message)
                {
                    case NewProcess:
                        Add((int)number);
                        break;

                    case ProcessEnded or ProcessCrashed when _running.Remove((int)number, out var one):
                        _all[one.At] = Measured(_all[one.At], one.Handle, isOver: true);
                        CloseHandle(one.Handle);
                        break;

                    case NothingLeft:
                        CloseHandle(_inner);
                        CloseHandle(_job);
                        CloseHandle(_port);
                        return;
                }
            }
        }
    }

    private void Add(int id)
    {
        const uint readBasics = 0x1000;
        const uint wait = 0x100000;
        var process = OpenProcess(readBasics | wait, false, id);

        if (process == 0)
        {
            var now = DateTime.UtcNow;
            _all.Add(new(id, null, null, 0, now) { Ended = now });
            return;
        }

        var name = new StringBuilder(1024);
        var length = name.Capacity;
        var isNamed = QueryFullProcessImageNameW(process, 0, name, ref length);

        _running[id] = (process, _all.Count);
        _all.Add(Measured(
            new(id, isNamed ? Path.GetFileNameWithoutExtension(name.ToString()) : null, CommandOf(process), ParentOf(process), DateTime.UtcNow),
            process,
            isOver: false));
    }

    private static RecordedProcess Measured(RecordedProcess process, nint handle, bool isOver)
    {
        if (!GetProcessTimes(handle, out var started, out var ended, out var inWindows, out var inItself))
        {
            return isOver ? process with { Ended = DateTime.UtcNow } : process;
        }

        GetExitCodeProcess(handle, out var code);

        return process with
        {
            Started = DateTime.FromFileTimeUtc(started),
            Ended = !isOver ? null : ended > 0 ? DateTime.FromFileTimeUtc(ended) : DateTime.UtcNow,
            Busy = TimeSpan.FromTicks(inWindows + inItself),
            Code = isOver ? code : 0,
        };
    }

    private static string? CommandOf(nint process)
    {
        const int commandLine = 60;
        const int most = 66_000;
        var buffer = Marshal.AllocHGlobal(most);

        try
        {
            return NtQueryInformationProcess(process, commandLine, buffer, most, out _) == 0 && Marshal.ReadIntPtr(buffer, 8) is not 0 and var text
                ? Marshal.PtrToStringUni(text, (ushort)Marshal.ReadInt16(buffer) / 2)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static int ParentOf(nint process)
    {
        const int basics = 0;
        const int size = 48;
        const int parent = 40;
        var buffer = Marshal.AllocHGlobal(size);

        try
        {
            return NtQueryInformationProcess(process, basics, buffer, size, out _) == 0 ? (int)Marshal.ReadInt64(buffer, parent) : 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>All of Kitbelt's, and the given ones.</summary>
    private static char[] Variables(IReadOnlyDictionary<string, string> more)
    {
        var all = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            all[(string)entry.Key] = (string)entry.Value!;
        }

        foreach (var (name, value) in more)
        {
            all[name] = value;
        }

        // An array, because .NET would hand on a text only up to its first zero.
        return [.. string.Concat(all.Select(entry => $"{entry.Key}={entry.Value}\0")), '\0'];
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateIoCompletionPort(nint file, nint port, nint key, uint threads);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateJobObjectW(nint security, nint name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(nint job, int kind, ref Port port, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(nint job, int kind, byte[] limits, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(nint job, nint process);

    [DllImport("kernel32.dll")]
    private static extern bool GetQueuedCompletionStatus(nint port, out uint message, out nint key, out nint number, uint wait);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(
        string program, StringBuilder command, nint security, nint threadSecurity, bool isInherited, uint how, char[] variables, string folder,
        ref Look look, out Started started);

    [DllImport("kernel32.dll")]
    private static extern uint ResumeThread(nint thread);

    [DllImport("kernel32.dll")]
    private static extern bool TerminateProcess(nint process, uint code);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool isInherited, int id);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(nint process, uint how, StringBuilder name, ref int length);

    [DllImport("kernel32.dll")]
    private static extern bool GetProcessTimes(nint process, out long started, out long ended, out long inWindows, out long inItself);

    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeProcess(nint process, out int code);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint process, int kind, nint result, int size, out int needed);

    [StructLayout(LayoutKind.Sequential)]
    private struct Port
    {
        public nint Key;
        public nint Where;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Started
    {
        public nint Process;
        public nint Thread;
        public int Id;
        public int ThreadId;
    }

    /// <summary>STARTUPINFO. Only its size is needed.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Look
    {
        public int Size;
        public nint Reserved;
        public nint Desktop;
        public nint Title;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Columns;
        public int Lines;
        public int Colors;
        public int Flags;
        public short Show;
        public short MoreSize;
        public nint More;
        public nint Input;
        public nint Output;
        public nint Errors;
    }
}
