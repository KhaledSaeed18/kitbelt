using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Kitbelt.Core.Processes;

/// <summary>What Windows tells about every process, also about those of other users.</summary>
/// <param name="Memory">The memory only this process uses, in bytes. Task Manager shows the same number.</param>
/// <param name="Parent">The process that started it. It may have ended, and its number may be in use again.</param>
internal sealed record ProcessEntry(int Id, string Name, DateTime Started, long Memory, int Parent);

/// <summary>Reads all processes with a single question to Windows.</summary>
internal static class ProcessTable
{
    public static IReadOnlyList<ProcessEntry> Read()
    {
        const int allProcesses = 5;
        const int tooSmall = unchecked((int)0xC0000004);

        for (var size = 1024 * 1024; ; size *= 2)
        {
            var table = Marshal.AllocHGlobal(size);

            try
            {
                var status = NtQuerySystemInformation(allProcesses, table, size, out _);
                if (status == 0)
                {
                    return ReadEntries(table);
                }

                if (status != tooSmall)
                {
                    throw new Win32Exception(RtlNtStatusToDosError(status));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(table);
            }
        }
    }

    private static List<ProcessEntry> ReadEntries(nint entry)
    {
        // Where the values are in SYSTEM_PROCESS_INFORMATION on 64-bit Windows.
        const int memory = 8;
        const int started = 32;
        const int nameSize = 56;
        const int name = 64;
        const int id = 80;
        const int parent = 88;

        var entries = new List<ProcessEntry>();

        while (true)
        {
            // Process 0 only stands for the time when nothing runs.
            if (Marshal.ReadInt32(entry, id) is var number and not 0)
            {
                entries.Add(new ProcessEntry(
                    number,
                    WithoutExe(Marshal.PtrToStringUni(
                        Marshal.ReadIntPtr(entry, name), Marshal.ReadInt16(entry, nameSize) / 2)),
                    DateTime.FromFileTimeUtc(Marshal.ReadInt64(entry, started)),
                    Marshal.ReadInt64(entry, memory),
                    Marshal.ReadInt32(entry, parent)));
            }

            var next = Marshal.ReadInt32(entry);
            if (next == 0)
            {
                return entries;
            }

            entry += next;
        }
    }

    private static string WithoutExe(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int kind, nint table, int size, out int needed);

    [DllImport("ntdll.dll")]
    private static extern int RtlNtStatusToDosError(int status);
}
