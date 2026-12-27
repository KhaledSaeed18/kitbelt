using System.Runtime.InteropServices;
using System.Text;

namespace Kitbelt.Core.Processes;

/// <summary>
/// Reads which files and folders programs have open right now, and which programs and libraries they run. It costs the
/// same for one file as for a hundred thousand, but it can't look into programs that run as administrator.
/// </summary>
internal static class OpenFiles
{
    // A file that waits for something, such as a watched folder, doesn't tell its name until then.
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250);

    /// <summary>Everything in the folder that is open, by process.</summary>
    /// <param name="folder">Its real path, without links in it.</param>
    public static IReadOnlyList<(int ProcessId, string Path)> In(string folder, CancellationToken stop)
    {
        var start = folder.TrimEnd('\\') + '\\';
        var found = new HashSet<(int, string)>();
        var processes = new Dictionary<int, nint>();

        try
        {
            foreach (var (id, handle) in Handles())
            {
                if (!processes.ContainsKey(id))
                {
                    const uint copyHandles = 0x40;
                    const uint readMemory = 0x10;
                    const uint readDetails = 0x400;
                    processes[id] = id == Environment.ProcessId ? 0 : OpenProcess(copyHandles | readMemory | readDetails, false, id);
                }
            }

            foreach (var (id, process) in processes.Where(entry => entry.Value != 0))
            {
                stop.ThrowIfCancellationRequested();

                foreach (var file in Modules(process).Where(IsInside))
                {
                    found.Add((id, file));
                }
            }

            foreach (var (id, file) in Names([.. Handles().Where(entry => processes.GetValueOrDefault(entry.ProcessId) != 0)], processes, stop))
            {
                if (IsInside(file))
                {
                    found.Add((id, file));
                }
            }
        }
        finally
        {
            foreach (var process in processes.Values.Where(process => process != 0))
            {
                CloseHandle(process);
            }
        }

        return [.. found];

        bool IsInside(string path) => (path + '\\').StartsWith(start, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The path without links in it, or null when it can't be opened.</summary>
    public static string? RealPath(nint file)
    {
        var name = new StringBuilder(1024);
        const uint asOpened = 8;
        var length = GetFinalPathNameByHandleW(file, name, name.Capacity, asOpened);

        if (length > name.Capacity)
        {
            name.EnsureCapacity(length);
            length = GetFinalPathNameByHandleW(file, name, name.Capacity, asOpened);
        }

        return length == 0 ? null : name.ToString() switch
        {
            var share when share.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) => @"\\" + share[8..],
            var path when path.StartsWith(@"\\?\", StringComparison.Ordinal) => path[4..],
            var path => path,
        };
    }

    /// <summary>
    /// The names behind the handles. One that doesn't answer keeps its thread waiting, and another thread goes on after it.
    /// </summary>
    private static List<(int ProcessId, string Path)> Names(
        IReadOnlyList<(int ProcessId, nint Handle)> handles, Dictionary<int, nint> processes, CancellationToken stop)
    {
        var turns = new Turns();
        var next = 0;

        while (next < handles.Count)
        {
            stop.ThrowIfCancellationRequested();

            var turn = new Turn(next);
            turns.Current = turn;
            var worker = new Thread(() => Work(turn)) { IsBackground = true, Name = "Open files" };
            worker.Start();

            var last = -1;

            // As long as it gets on, it can take its time.
            while (!worker.Join(Patience))
            {
                stop.ThrowIfCancellationRequested();

                if (turn.At == last)
                {
                    break;
                }

                last = turn.At;
            }

            next = worker.IsAlive ? turn.At + 1 : handles.Count;
        }

        turns.Current = null;

        lock (turns)
        {
            return [.. turns.Found];
        }

        void Work(Turn turn)
        {
            for (; turn.At < handles.Count && turns.Current == turn && !stop.IsCancellationRequested; turn.At++)
            {
                var (id, handle) = handles[turn.At];

                if (!DuplicateHandle(processes[id], handle, -1, out var own, 0, false, 0))
                {
                    continue;
                }

                try
                {
                    const int onDisk = 1;

                    if (GetFileType(own) == onDisk && RealPath(own) is { } path)
                    {
                        lock (turns)
                        {
                            turns.Found.Add((id, path));
                        }
                    }
                }
                finally
                {
                    CloseHandle(own);
                }
            }
        }
    }

    private sealed class Turns
    {
        public List<(int ProcessId, string Path)> Found { get; } = [];

        public volatile Turn? Current;
    }

    private sealed class Turn(int at)
    {
        public volatile int At = at;
    }

    /// <summary>The program itself, and what it has loaded.</summary>
    private static IEnumerable<string> Modules(nint process)
    {
        const uint all = 3;
        var modules = new nint[1024];

        if (!K32EnumProcessModulesEx(process, modules, modules.Length * nint.Size, out var needed, all))
        {
            yield break;
        }

        var name = new StringBuilder(1024);

        foreach (var module in modules.Take(needed / nint.Size))
        {
            if (K32GetModuleFileNameExW(process, module, name, name.Capacity) > 0)
            {
                yield return name.ToString();
            }
        }
    }

    /// <summary>All open files, folders and pipes of all processes.</summary>
    private static List<(int ProcessId, nint Handle)> Handles()
    {
        const int allHandles = 64;
        const int tooSmall = unchecked((int)0xC0000004);

        // One of our own tells which kind of object is a file, because that number changes with Windows.
        using var own = File.OpenHandle(Path.Combine(Environment.SystemDirectory, "ntdll.dll"));

        for (var size = 16 * 1024 * 1024; ; size *= 2)
        {
            var table = Marshal.AllocHGlobal(size);

            try
            {
                var status = NtQuerySystemInformation(allHandles, table, size, out _);

                if (status == 0)
                {
                    return Read(table, own.DangerousGetHandle());
                }

                if (status != tooSmall)
                {
                    return [];
                }
            }
            finally
            {
                Marshal.FreeHGlobal(table);
            }
        }
    }

    private static List<(int ProcessId, nint Handle)> Read(nint table, nint own)
    {
        // Where the values are in SYSTEM_HANDLE_INFORMATION_EX on 64-bit Windows.
        const int first = 16;
        const int entrySize = 40;
        const int processId = 8;
        const int handle = 16;
        const int kind = 30;

        var count = (int)Marshal.ReadInt64(table);
        var all = new List<(int ProcessId, nint Handle, short Kind)>(count);

        for (var i = 0; i < count; i++)
        {
            var entry = table + first + (i * entrySize);
            all.Add(((int)Marshal.ReadInt64(entry, processId), Marshal.ReadIntPtr(entry, handle), Marshal.ReadInt16(entry, kind)));
        }

        var file = all.Find(entry => entry.ProcessId == Environment.ProcessId && entry.Handle == own).Kind;
        return [.. all.Where(entry => entry.Kind == file).Select(entry => (entry.ProcessId, entry.Handle))];
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int kind, nint table, int size, out int needed);

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool isInherited, int id);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll")]
    private static extern bool DuplicateHandle(nint from, nint handle, nint to, out nint copy, uint access, bool isInherited, uint how);

    [DllImport("kernel32.dll")]
    private static extern int GetFileType(nint file);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetFinalPathNameByHandleW(nint file, StringBuilder path, int length, uint how);

    [DllImport("kernel32.dll")]
    private static extern bool K32EnumProcessModulesEx(nint process, [Out] nint[] modules, int size, out int needed, uint which);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int K32GetModuleFileNameExW(nint process, nint module, StringBuilder name, int length);
}
