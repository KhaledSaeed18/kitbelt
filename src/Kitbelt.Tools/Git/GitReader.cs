using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Git;

/// <summary>Finds out what is going on in a repository. It only reads.</summary>
internal static class GitReader
{
    // One slow repository must not hold up the others.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    // Far more than anybody has on branches they forgot. The newest come first.
    private const string MostCommits = "--max-count=10000";

    private static readonly (string File, string? What)[] Signs =
        [("MERGE_HEAD", "merge"), ("CHERRY_PICK_HEAD", "cherry-pick"), ("REVERT_HEAD", "revert"), ("BISECT_LOG", "bisect")];

    /// <exception cref="GitProblem">Git doesn't answer.</exception>
    public static GitState Read(GitProgram git, string folder)
    {
        var until = DateTime.UtcNow + Limit;
        IReadOnlyList<(string Name, string Value)> off = [];
        var settings = GitSettings.Read(Ask("config", "--show-scope", "--null", "--list"));
        off = settings.FiltersOff;
        var hasRemote = settings.Remotes.Count > 0;
        var place = GitFolder.Of(folder);
        var (unfinished, branch) = place is null ? (null, null) : Unfinished(place);

        // A worktree shares its stashes and the other branches with the repository it belongs to, which shows them.
        var isExtra = place is not null && File.Exists(Path.Combine(place, "commondir"));

        // Starting Git takes longer than its answer, so both questions go out together.
        var others = hasRemote && !isExtra ? OwnThread.Run(() => OtherBranches("HEAD")) : null;

        // What changed inside a submodule stays out, because Git would follow the settings in there.
        var status = GitStatus.Read(Ask(
            "status", "--porcelain=v2", "--branch", "--ahead-behind", "--show-stash", "-z", "--ignore-submodules=dirty"));

        return new()
        {
            Branch = status.Branch ?? branch,
            Changed = status.Changed,
            Conflicts = status.Conflicts,
            NotPushed = !hasRemote || status.IsEmpty || status.Branch is null ? 0
                : status.IsConnected ? status.Ahead
                : Count("HEAD", "--not", "--remotes"),
            IsOnlyHere = !status.IsConnected,
            HasRemote = hasRemote,
            ToPull = status.Behind,
            // In the middle of a rebase it is normal, and says nothing.
            Loose = status.Branch is null && unfinished is null && !status.IsEmpty ? Count("HEAD", "--not", "--branches", "--remotes", "--tags") : 0,
            // Without a commit there is no HEAD, and Git refuses the question.
            OtherBranches = others is null ? [] : status.IsEmpty ? OtherBranches() : others.GetAwaiter().GetResult(),
            Stashes = isExtra ? 0 : status.Stashes,
            Unfinished = unfinished,
            WebPage = settings.WebPage(status.Branch),
        };

        string Ask(params string[] question) => git.Ask(folder, until, off, question);

        int Count(params string[] commits) =>
            int.Parse(Ask(["rev-list", "--count", .. commits]).Trim(), CultureInfo.InvariantCulture);

        string[] OtherBranches(params string[] here)
        {
            var onlyHere = Ask(["rev-list", MostCommits, "--branches", "--not", "--remotes", .. here])
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .ToHashSet();

            return onlyHere.Count == 0
                ? []
                :
                [
                    .. Ask("for-each-ref", "--format=%(objectname) %(refname:lstrip=2)", "refs/heads")
                        .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                        .Select(line => line.Split(' ', 2))
                        .Where(parts => parts.Length == 2 && onlyHere.Contains(parts[0]))
                        .Select(parts => parts[1]),
                ];
        }
    }

    /// <summary>What was started and not finished, and the branch it is about when Git took it away for that time.</summary>
    private static (string? What, string? Branch) Unfinished(string place)
    {
        foreach (var name in (string[])["rebase-merge", "rebase-apply"])
        {
            if (Directory.Exists(Path.Combine(place, name)))
            {
                var file = Path.Combine(place, name, "head-name");
                const string start = "refs/heads/";
                var branch = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
                return ("rebase", branch.StartsWith(start, StringComparison.Ordinal) ? branch[start.Length..] : null);
            }
        }

        return (Signs.FirstOrDefault(sign => File.Exists(Path.Combine(place, sign.File))).What, null);
    }
}
