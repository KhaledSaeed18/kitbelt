using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Git;

namespace Kitbelt.Tools.Disk;

/// <summary>Deletes a folder that comes back by itself, after a last look at whether that is still true.</summary>
internal static class FolderEmptier
{
    // They only look at folders, and let them be deleted.
    private static readonly string[] Onlookers = ["explorer", "SearchIndexer", "SearchProtocolHost", "MsMpEng"];

    public static ActionResult Delete(DiskPlace place)
    {
        if (!Directory.Exists(place.Folder))
        {
            return new($"{place.Name} is already gone.", Worked: true);
        }

        if (Objection(place) is { } objection)
        {
            return new($"{objection} Nothing was deleted.", Worked: false);
        }

        var before = FolderSizes.Measure(place.Folder, CancellationToken.None);
        var problems = new List<string>();
        Empty(new(place.Folder), problems);

        // A tool may expect its cache to be there, so that folder stays. In a project it would only be in the way.
        if (problems.Count == 0 && place.Project is not null)
        {
            Try(() => Directory.Delete(place.Folder), problems);
        }

        FolderSizes.Shared.Forget(place.Folder);

        var left = Directory.Exists(place.Folder) ? FolderSizes.Measure(place.Folder, CancellationToken.None) : 0;
        var freed = ByteText.Of(Math.Max(0, before - left));

        return problems.Count == 0
            ? new($"{freed} deleted.", Worked: true)
            : new($"{freed} deleted. {problems.Count:N0} files or folders are still there. {problems[0]}", Worked: false);
    }

    /// <summary>Why it can't be deleted, or null.</summary>
    internal static string? Objection(DiskPlace place)
    {
        var folder = new DirectoryInfo(place.Folder);

        // With an odd setting, a cache could be a whole drive, or the folder with everything of the user.
        if (folder.Parent is null || Contains(folder.FullName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
        {
            return $"{place.Folder} holds more than that.";
        }

        if (place.MadeFrom is { } file && !File.Exists(file))
        {
            return $"{Path.GetFileName(file)} is gone, so it couldn't be made again.";
        }

        if (place.Project is { } project && AboutGit(project, place.Folder) is { } reason)
        {
            return reason;
        }

        var users = FileUsers.Of(place.Folder, CancellationToken.None).Users.Select(user => user.ProcessId).ToHashSet();
        var names = users.Count == 0 ? [] : Snapshot.Take().Processes
            .Where(process => users.Contains(process.Id) && !Onlookers.Contains(process.Name, StringComparer.OrdinalIgnoreCase))
            .Select(process => process.Name)
            .Distinct()
            .ToArray();

        return names.Length == 0 ? null : $"{string.Join(", ", names)} {(names.Length == 1 ? "uses" : "use")} it right now.";
    }

    private static bool Contains(string folder, string other) =>
        (Path.TrimEndingDirectorySeparator(other) + '\\').StartsWith(Path.TrimEndingDirectorySeparator(folder) + '\\', StringComparison.OrdinalIgnoreCase);

    /// <summary>Some projects keep what others build again. Null when Git keeps nothing of the folder.</summary>
    private static string? AboutGit(string project, string folder)
    {
        const string unknown = "Git doesn't say whether it keeps files of it.";

        // A folder, or in a worktree a file.
        if (!Path.Exists(Path.Combine(project, ".git")))
        {
            return null;
        }

        try
        {
            return GitProgram.Find()?.Ask(project, DateTime.UtcNow.AddSeconds(10), [], "ls-files", "-z", "--", folder) switch
            {
                null => unknown,
                "" => null,
                _ => "Git keeps files of it.",
            };
        }
        catch (GitProblem)
        {
            return unknown;
        }
    }

    /// <summary>Deletes everything in it. Of a link only the link goes, and never what it leads to.</summary>
    private static void Empty(DirectoryInfo folder, List<string> problems)
    {
        FileSystemInfo[] all = [];
        Try(() => all = folder.GetFileSystemInfos(), problems);

        foreach (var entry in all)
        {
            if (entry is DirectoryInfo inside && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                Empty(inside, problems);
            }

            Try(() =>
            {
                // Go marks its modules as read-only, and Windows then keeps them.
                if ((entry.Attributes & FileAttributes.ReadOnly) != 0)
                {
                    entry.Attributes &= ~FileAttributes.ReadOnly;
                }

                // Without all that is in it. If something is left, the folder stays.
                entry.Delete();
            }, problems);
        }
    }

    private static void Try(Action work, List<string> problems)
    {
        try
        {
            work();
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            problems.Add(problem.Message);
        }
    }
}
