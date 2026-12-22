using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>A folder that can hold files for agents.</summary>
/// <param name="IsStart">
/// Whether agents are started in it, as far as is known. Of a folder that is only above such a one, they read less.
/// </param>
internal sealed record AgentPlace(string Folder, DateTime? LastUsed, bool IsStart);

/// <summary>Collects the folders to look in: the projects, where agents were used, and the folders above.</summary>
internal static class AgentPlaces
{
    // Copies of a project that Claude Code makes, to work on several things at a time.
    private const string Worktrees = @"\.claude\worktrees\";

    /// <param name="used">Folders that an agent knows. Some may be gone.</param>
    /// <returns>The last used first.</returns>
    public static IReadOnlyList<AgentPlace> Find(string home, IEnumerable<FoundProject> projects, IEnumerable<string> used)
    {
        var places = new Dictionary<string, AgentPlace>(StringComparer.OrdinalIgnoreCase);

        foreach (var project in projects)
        {
            places.TryAdd(project.Project.Folder, new(project.Project.Folder, project.LastUsed, IsStart: true));
        }

        foreach (var path in used)
        {
            if (AgentFiles.Folder(path) is { } folder
                && !folder.Contains(Worktrees, StringComparison.OrdinalIgnoreCase)
                && IsOnThisPc(folder)
                && Directory.Exists(folder))
            {
                places.TryAdd(folder, new(folder, null, IsStart: true));
            }
        }

        var repositories = new ProjectFinder(home);

        foreach (var folder in places.Keys.ToArray())
        {
            // What a drive itself holds is no project.
            for (var above = Path.GetDirectoryName(folder);
                above is not null && Path.GetDirectoryName(above) is not null && !IsSame(folder, home);
                above = Path.GetDirectoryName(above))
            {
                places.TryAdd(above, new(above, null, IsStart: repositories.Find(above) is not null));

                if (IsSame(above, home))
                {
                    break;
                }
            }
        }

        return
        [
            .. places.Values
                .Where(place => Path.GetDirectoryName(place.Folder) is not null)
                .OrderByDescending(place => place.LastUsed ?? DateTime.MinValue)
                .ThenBy(place => Path.GetFileName(place.Folder), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(place => place.Folder, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>Another PC that is off would keep the list waiting for a long time.</summary>
    public static bool IsOnThisPc(string path)
    {
        try
        {
            return Path.GetPathRoot(path) is [var letter, ':', ..] && new DriveInfo(letter.ToString()).DriveType != DriveType.Network;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsSame(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);
}
