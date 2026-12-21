namespace Kitbelt.Core.Processes;

/// <summary>Finds the project a folder belongs to: the closest folder above it with a Git repository.</summary>
/// <param name="home">
/// The user's own folder. Some people keep their settings there in Git, and then everything would
/// belong to that one project, so it never counts as one.
/// </param>
public sealed class ProjectFinder(string home)
{
    private readonly Dictionary<string, Project?> _found = new(StringComparer.OrdinalIgnoreCase);

    public Project? Find(string folder)
    {
        if (_found.TryGetValue(folder, out var known))
        {
            return known;
        }

        // Only a drive has no folder above it.
        var above = Path.GetDirectoryName(folder);
        var project = above is null ? null : IsProject(folder, home) ? new Project(folder) : Find(above);

        return _found[folder] = project;
    }

    internal static bool IsProject(string folder, string home) =>
        !folder.Equals(home, StringComparison.OrdinalIgnoreCase)
        // In a worktree or a submodule, .git is a file.
        && Path.Exists(Path.Combine(folder, ".git"));
}
