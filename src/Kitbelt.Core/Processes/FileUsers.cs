using System.Diagnostics;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Kitbelt.Core.Processes;

/// <summary>A process, and what it uses.</summary>
/// <param name="Paths">Files and folders, in the order they were found.</param>
public sealed record FileUser(int ProcessId, IReadOnlyList<string> Paths);

/// <param name="IsComplete">
/// False when the folder was too large to ask Windows about each file. Programs that run as administrator can be missing then.
/// </param>
public sealed record FileUse(IReadOnlyList<FileUser> Users, bool IsComplete);

/// <summary>Finds the processes that use a file, or anything in a folder. It opens nothing for reading.</summary>
public static class FileUsers
{
    // Windows takes some milliseconds for each file, so this is enough for about a thousand.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    /// <exception cref="OperationCanceledException">It was told to stop.</exception>
    public static FileUse Of(string path, CancellationToken stop) => Of(path, Patience, stop);

    /// <param name="patience">How long to ask about single files, before looking at all programs instead.</param>
    internal static FileUse Of(string path, TimeSpan patience, CancellationToken stop)
    {
        var users = new SortedDictionary<int, SortedSet<string>>();
        var watch = Stopwatch.StartNew();

        // The folder itself always, because its own users matter most.
        Add(path);

        var isComplete = !Directory.Exists(path) || Parallel.ForEach(
            Inside(path),
            new ParallelOptions { CancellationToken = stop, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            (entry, loop) =>
            {
                if (watch.Elapsed > patience)
                {
                    loop.Stop();
                    return;
                }

                Add(entry);
            }).IsCompleted;

        if (!isComplete && RealPath(path) is { } real)
        {
            foreach (var (id, file) in OpenFiles.In(real, stop))
            {
                // As the user wrote it, also when there is a link in it.
                Remember(id, file.Length <= real.Length ? path : Path.Join(path, file[real.Length..]));
            }
        }

        stop.ThrowIfCancellationRequested();
        return new([.. users.Select(user => new FileUser(user.Key, [.. user.Value]))], isComplete);

        void Add(string entry)
        {
            foreach (var id in Ask(entry))
            {
                Remember(id, entry);
            }
        }

        void Remember(int id, string entry)
        {
            lock (users)
            {
                if (!users.TryGetValue(id, out var paths))
                {
                    users[id] = paths = new(StringComparer.OrdinalIgnoreCase);
                }

                paths.Add(entry);
            }
        }
    }

    /// <summary>All files and folders in it. A link to another folder counts, and what is behind it doesn't.</summary>
    private static FileSystemEnumerable<string> Inside(string folder) =>
        new(folder, (ref FileSystemEntry entry) => entry.ToFullPath(), new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        })
        {
            ShouldRecursePredicate = (ref FileSystemEntry entry) => (entry.Attributes & FileAttributes.ReparsePoint) == 0,
        };

    /// <summary>Opens it without its content, so nobody has to wait for that.</summary>
    private static SafeFileHandle Open(string path)
    {
        const uint onlyAttributes = 0x80;
        const uint sharedWithAll = 7;
        const uint existing = 3;
        const uint folderToo = 0x02000000;
        const uint linkItself = 0x00200000;

        // Written this way, a path can be longer than 260 letters.
        var full = path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\" + path;

        return CreateFileW(full, onlyAttributes, sharedWithAll, 0, existing, folderToo | linkItself, 0);
    }

    private static string? RealPath(string path)
    {
        using var file = Open(path);
        return file.IsInvalid ? null : OpenFiles.RealPath(file.DangerousGetHandle());
    }

    private static IEnumerable<int> Ask(string path)
    {
        const int processesThatUseIt = 47;
        const int tooSmall = unchecked((int)0xC0000004);

        using var file = Open(path);

        // It is gone in the meantime, or belongs to somebody else.
        if (file.IsInvalid)
        {
            return [];
        }

        for (var size = 1024; size <= 1024 * 1024; size *= 8)
        {
            var buffer = Marshal.AllocHGlobal(size);

            try
            {
                var status = NtQueryInformationFile(file, out _, buffer, size, processesThatUseIt);

                if (status == 0)
                {
                    // A count, and then the numbers. Kitbelt has just opened it itself.
                    return
                    [
                        .. Enumerable.Range(1, Marshal.ReadInt32(buffer))
                            .Select(at => (int)Marshal.ReadIntPtr(buffer, at * nint.Size))
                            .Where(id => id != Environment.ProcessId),
                    ];
                }

                if (status != tooSmall)
                {
                    return [];
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return [];
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(
        string path, uint access, uint share, nint security, uint how, uint flags, nint template);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationFile(SafeFileHandle file, out Outcome outcome, nint buffer, int size, int kind);

    [StructLayout(LayoutKind.Sequential)]
    private struct Outcome
    {
        public nint Status;
        public nint Information;
    }
}
