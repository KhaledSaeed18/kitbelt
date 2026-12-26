namespace Kitbelt.Core.Processes;

/// <summary>Where Git keeps what it knows about a project.</summary>
public static class GitFolder
{
    /// <returns>Null when a file is there instead that names no folder.</returns>
    public static string? Of(string project)
    {
        const string start = "gitdir:";
        var git = Path.Combine(project, ".git");

        if (!File.Exists(git))
        {
            return git;
        }

        // In a worktree or a submodule, .git is a file that names the real folder.
        var line = File.ReadLines(git).FirstOrDefault() ?? "";

        return line.StartsWith(start, StringComparison.Ordinal)
            ? Path.GetFullPath(line[start.Length..].Trim(), project)
            : null;
    }
}
