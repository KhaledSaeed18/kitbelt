using System.IO.Enumeration;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core;

/// <summary>A file or a folder that search can find.</summary>
public sealed record NamedFile(string Folder, string Name, bool IsFolder, DateTime Changed)
{
    // Windows runs these instead of showing them. Nobody expects that from a search.
    private static readonly HashSet<string> Programs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".cpl", ".msi", ".msix", ".appx", ".appinstaller", ".bat", ".cmd", ".ps1", ".vbs", ".vbe",
        ".js", ".jse", ".wsf", ".wsh", ".hta", ".reg", ".jar", ".py", ".pyw", ".rb", ".pl", ".sh", ".lnk", ".url", ".msc", ".inf",
    };

    public string Path => System.IO.Path.Combine(Folder, Name);

    /// <summary>Whether opening it would start something. Then it is shown in its folder instead.</summary>
    public bool IsProgram => !IsFolder && Programs.Contains(System.IO.Path.GetExtension(Name));
}

/// <summary>
/// The names of the user's files. Only names are read, never what is in a file. The index of Windows isn't used,
/// because it leaves out most of what belongs to a project.
/// </summary>
public sealed class FileNames
{
    /// <summary>Fewer letters would find almost everything.</summary>
    public const int FewestLetters = 3;

    // More than anybody has by hand. It keeps the list small when a folder holds a backup of a server.
    private const int MostFiles = 200_000;

    // What programs make, and nobody looks for by name.
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppData", "node_modules", "bin", "obj", "venv", "__pycache__", "bower_components",
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "Recovery", "PerfLogs",
    };

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    private readonly List<NamedFile> _files;

    private FileNames(List<NamedFile> files) => _files = files;

    public static FileNames None { get; } = new([]);

    public int Count => _files.Count;

    /// <summary>
    /// Reads the names in the user's folder, in projects outside of it, and on other built-in drives. It can take
    /// some seconds, so call it outside the thread of the window.
    /// </summary>
    public static FileNames Read()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var system = Path.GetPathRoot(Environment.SystemDirectory);

        return Read(
        [
            home,
            .. ProjectFolders.Known().Select(found => found.Project.Folder),
            .. DriveInfo.GetDrives()
                .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady && drive.Name != system)
                .Select(drive => drive.RootDirectory.FullName),
        ]);
    }

    internal static FileNames Read(IEnumerable<string> places, int most = MostFiles)
    {
        var files = new List<NamedFile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Level by level, so what is close is found even when there is too much.
        var waiting = new Queue<string>(places);

        while (files.Count < most && waiting.TryDequeue(out var folder))
        {
            if (!seen.Add(Path.TrimEndingDirectorySeparator(folder)))
            {
                continue;
            }

            foreach (var file in In(folder))
            {
                files.Add(file);

                if (file.IsFolder)
                {
                    waiting.Enqueue(file.Path);
                }
            }
        }

        return new(files);
    }

    /// <summary>The files whose name fits, best first. A word can also be in the name of a folder around it.</summary>
    public IReadOnlyList<NamedFile> Find(string typed, int most)
    {
        var words = typed.Split([' ', '\\', '/'], StringSplitOptions.RemoveEmptyEntries);

        if (words.Sum(word => word.Length) < FewestLetters)
        {
            return [];
        }

        return
        [
            .. _files
                .Select(file => (File: file, Rank: Rank(file, words)))
                .Where(found => found.Rank >= 0)
                .OrderBy(found => found.Rank)
                .ThenByDescending(found => found.File.Changed)
                .Take(most)
                .Select(found => found.File),
        ];
    }

    /// <summary>How well it fits, 0 for best and -1 for not at all.</summary>
    private static int Rank(NamedFile file, string[] words)
    {
        var worst = 0;
        var isInName = false;

        foreach (var word in words)
        {
            var place = file.Name.IndexOf(word, StringComparison.CurrentCultureIgnoreCase);

            if (place < 0)
            {
                if (!file.Folder.Contains(word, StringComparison.CurrentCultureIgnoreCase))
                {
                    return -1;
                }

                continue;
            }

            isInName = true;
            var isWhole = place == 0 && (file.Name.Length == word.Length || Path.GetFileNameWithoutExtension(file.Name.AsSpan()).Length == word.Length);
            worst = Math.Max(worst, isWhole ? 0 : place == 0 ? 1 : !char.IsLetterOrDigit(file.Name[place - 1]) ? 2 : 3);
        }

        return isInName ? worst : -1;
    }

    private static List<NamedFile> In(string folder)
    {
        try
        {
            return
            [
                .. new FileSystemEnumerable<NamedFile>(
                    folder,
                    (ref FileSystemEntry entry) => new(folder, entry.FileName.ToString(), entry.IsDirectory, entry.LastWriteTimeUtc.UtcDateTime),
                    Options)
                {
                    ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                        entry.FileName[0] is not ('.' or '$')
                        && (!entry.IsDirectory || !Skipped.GetAlternateLookup<ReadOnlySpan<char>>().Contains(entry.FileName))
                        // A link can lead back to where it is. Folders of OneDrive only look like one.
                        && ((entry.Attributes & FileAttributes.ReparsePoint) == 0 || entry.ToFileSystemInfo().LinkTarget is null),
                },
            ];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
