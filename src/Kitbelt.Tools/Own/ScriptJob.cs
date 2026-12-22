using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kitbelt.Tools.Own;

/// <summary>
/// Holds a script and everything it starts, so that all of it can be ended. Windows also ends it when this program
/// goes away, in whatever way.
/// </summary>
internal sealed class ScriptJob : IDisposable
{
    private const int ExtendedLimits = 9;
    private const uint EndWithThisProgram = 0x2000;

    private readonly nint _job;

    public ScriptJob()
    {
        _job = CreateJobObjectW(0, 0);

        if (_job == 0)
        {
            throw new Win32Exception();
        }

        SetLimits(EndWithThisProgram);
    }

    public void Add(Process process)
    {
        // It may be over already.
        if (!AssignProcessToJobObject(_job, process.Handle) && !process.HasExited)
        {
            throw new Win32Exception();
        }
    }

    public void End() => TerminateJobObject(_job, 1);

    /// <summary>After a normal end, what the script opened may stay, such as an editor.</summary>
    public void LetGo() => SetLimits(0);

    public void Dispose() => CloseHandle(_job);

    private void SetLimits(uint flags)
    {
        var limits = new Limits { Flags = flags };

        if (!SetInformationJobObject(_job, ExtendedLimits, ref limits, Marshal.SizeOf<Limits>()))
        {
            throw new Win32Exception();
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateJobObjectW(nint security, nint name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(nint job, int kind, ref Limits limits, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(nint job, nint process);

    [DllImport("kernel32.dll")]
    private static extern bool TerminateJobObject(nint job, uint code);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION. Only the flags are used.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public long ProcessTime;
        public long JobTime;
        public uint Flags;
        public nint SmallestMemory;
        public nint LargestMemory;
        public uint Processes;
        public nint Affinity;
        public uint Priority;
        public uint Scheduling;
        public ulong Read1;
        public ulong Read2;
        public ulong Read3;
        public ulong Read4;
        public ulong Read5;
        public ulong Read6;
        public nint ProcessMemory;
        public nint JobMemory;
        public nint MostProcessMemory;
        public nint MostJobMemory;
    }
}
