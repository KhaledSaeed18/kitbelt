namespace Kitbelt.Core.Processes;

/// <param name="LastUsed">When something was last done with Git in it, in UTC. Null when that is unknown.</param>
public sealed record FoundProject(Project Project, DateTime? LastUsed);

/// <summary>Finds the projects on this PC, also those where nothing runs.</summary>
public static class ProjectFolders
{
    // Deep enough for Documents\GitHub\owner\project, and quick enough to look again now and then.
    private const int MaxDepth = 4;

    // With so many folders something else is going on, such as a backup of a whole drive.
    private const int MaxFolders = 20_000;

    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppData", "node_modules", "Windows", "Program Files", "Program Files (x86)", "ProgramData", "Users",
    };

    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(1);
    private static readonly Lock OneAtATime = new();
    private static IReadOnlyList<FoundProject> _known = [];
    private static DateTime _lookedAt;

    /// <summary>
    /// What was found last, by any tool, and at most a minute ago. Looking through the folders takes longer than
    /// reading what runs, and changes less often.
    /// </summary>
    public static IReadOnlyList<FoundProject> Known()
    {
        lock (OneAtATime)
        {
            if (DateTime.UtcNow - _lookedAt is var age && (age > LookEvery || age < TimeSpan.Zero))
            {
                _known = Find();
                _lookedAt = DateTime.UtcNow;
            }

            return _known;
        }
    }

    /// <summary>
    /// Looks in the user's folder and on every built-in drive. It can take a second, so call it outside the
    /// thread of the window.
    /// </summary>
    public static IReadOnlyList<FoundProject> Find()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var drives = DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady)
            .Select(drive => (drive.RootDirectory.FullName, MaxDepth - 1));

        return Find(home, [(home, MaxDepth), .. drives]);
    }

    /// <param name="places">Where to look, and how many folders deep.</param>
    internal static IReadOnlyList<FoundProject> Find(string home, IEnumerable<(string Folder, int Depth)> places)
    {
        var found = new List<FoundProject>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Level by level, so what is close is found even when there is too much to look at.
        var waiting = new Queue<(string Folder, int Depth)>(places);

        while (waiting.TryDequeue(out var next) && seen.Count < MaxFolders)
        {
            var (folder, depth) = next;

            if (!seen.Add(folder))
            {
                continue;
            }

            if (ProjectFinder.IsProject(folder, home))
            {
                found.Add(new FoundProject(new Project(folder), LastUsed(folder)));
                continue;
            }

            if (depth == 0)
            {
                continue;
            }

            foreach (var inside in FoldersIn(folder))
            {
                waiting.Enqueue((inside, depth - 1));
            }
        }

        return found;
    }

    private static List<string> FoldersIn(string folder)
    {
        try
        {
            return
            [
                .. new DirectoryInfo(folder)
                    .EnumerateDirectories()
                    .Where(inside => inside.Name[0] is not ('.' or '$')
                        && !Skipped.Contains(inside.Name)
                        && (inside.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0
                        // A link can lead back to where it is.
                        && inside.LinkTarget is null)
                    .Select(inside => inside.FullName),
            ];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Git writes at least one of these files with every commit, change of branch and fetch.</summary>
    internal static DateTime? LastUsed(string folder)
    {
        try
        {
            var git = Path.Combine(folder, ".git");

            // In a worktree or a submodule, .git is a file that names the real folder.
            if (File.Exists(git))
            {
                const string start = "gitdir:";
                var line = File.ReadLines(git).FirstOrDefault() ?? "";

                if (!line.StartsWith(start, StringComparison.Ordinal))
                {
                    return null;
                }

                git = Path.GetFullPath(line[start.Length..].Trim(), folder);
            }

            var times = new[] { "HEAD", "index", "FETCH_HEAD", "logs/HEAD" }
                .Select(name => new FileInfo(Path.Combine(git, name)))
                .Where(file => file.Exists)
                .Select(file => file.LastWriteTimeUtc)
                .ToArray();

            return times.Length == 0 ? null : times.Max();
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
