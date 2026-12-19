using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Kitbelt.Core.Processes;

/// <summary>
/// What a process keeps in its own memory: the folder it works in and the command that started it.
/// Windows has no call that tells the folder.
/// </summary>
internal sealed record ProcessDetails(string? Folder, string? Command)
{
    // Where the values are in the process and its parameters. 32-bit programs have their own copy.
    private static readonly Layout Wide = new(PointerSize: 8, Parameters: 0x20, Folder: 0x38, Command: 0x70);
    private static readonly Layout Narrow = new(PointerSize: 4, Parameters: 0x10, Folder: 0x24, Command: 0x40);

    /// <summary>
    /// Returns null when Windows doesn't allow it. That is so for programs that run as administrator
    /// or as another user.
    /// </summary>
    public static ProcessDetails? Read(int id)
    {
        const int readMemory = 0x10;
        const int readBasics = 0x1000;

        using var process = OpenProcess(readMemory | readBasics, false, id);
        if (process.IsInvalid)
        {
            return null;
        }

        var (block, layout) = FindBlock(process);
        if (ReadPointer(process, block + layout.Parameters, layout) is not (> 0 and var parameters))
        {
            return new ProcessDetails(null, null);
        }

        var folder = ReadText(process, parameters + layout.Folder, layout);

        return new ProcessDetails(
            folder is null ? null : Path.TrimEndingDirectorySeparator(folder),
            ReadText(process, parameters + layout.Command, layout));
    }

    private static (long Block, Layout Layout) FindBlock(SafeProcessHandle process)
    {
        const int basics = 0;
        const int narrowBlock = 26;

        var narrow = new byte[8];
        if (NtQueryInformationProcess(process, narrowBlock, narrow, narrow.Length, out _) == 0
            && BitConverter.ToInt64(narrow) is > 0 and var address)
        {
            return (address, Narrow);
        }

        var wide = new byte[48];
        return NtQueryInformationProcess(process, basics, wide, wide.Length, out _) == 0
            ? (BitConverter.ToInt64(wide, 8), Wide)
            : (0, Wide);
    }

    private static string? ReadText(SafeProcessHandle process, long at, Layout layout)
    {
        // The length comes first, and the address of the text follows in the next pointer.
        return ReadBytes(process, at, 2) is { } length
            && ReadPointer(process, at + layout.PointerSize, layout) is > 0 and var text
            && ReadBytes(process, text, BitConverter.ToUInt16(length)) is { Length: > 0 } bytes
            ? Encoding.Unicode.GetString(bytes)
            : null;
    }

    private static long? ReadPointer(SafeProcessHandle process, long at, Layout layout) =>
        ReadBytes(process, at, layout.PointerSize) switch
        {
            null => null,
            { Length: 4 } bytes => BitConverter.ToUInt32(bytes),
            var bytes => BitConverter.ToInt64(bytes),
        };

    private static byte[]? ReadBytes(SafeProcessHandle process, long at, int size)
    {
        var bytes = new byte[size];
        return ReadProcessMemory(process, (nint)at, bytes, size, out _) ? bytes : null;
    }

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int id);

    [DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(
        SafeProcessHandle process, nint at, byte[] bytes, nint size, out nint read);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(
        SafeProcessHandle process, int kind, byte[] result, int size, out int needed);

    private sealed record Layout(int PointerSize, int Parameters, int Folder, int Command);
}
