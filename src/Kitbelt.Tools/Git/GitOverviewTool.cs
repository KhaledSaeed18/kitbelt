using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Projects;

namespace Kitbelt.Tools.Git;

/// <summary>What Git says about one project, or why it says nothing.</summary>
internal sealed record GitAnswer(FoundProject Found, GitState? State, string? Problem);

/// <summary>Shows in which repositories there is work that isn't committed or pushed. It never changes any of them.</summary>
public static class GitOverviewTool
{
    private const int AtTheSameTime = 4;
    private const int MostNames = 3;

    // The page asks every two seconds, and each time Git has to look at all files of all projects.
    private const int RestTimes = 20;
    private static readonly TimeSpan ShortestRest = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestRest = TimeSpan.FromMinutes(1);

    private static readonly Lock OneAtATime = new();
    private static IReadOnlyList<GitAnswer> _last = [];
    private static long? _restUntil;

    public static ListTool Tool { get; } = new()
    {
        Id = "git-overview",
        Command = "git",
        Name = "Git overview",
        Description = "Uncommitted and unpushed work everywhere",
        Group = ToolGroups.Projects,
        Icon = "\uE8EE",
        OtherWords = ["uncommitted", "unpushed", "commits", "branches", "stash", "git status", "forgotten work", "did i push"],
        SearchHint = "Search by name, folder, branch or state, such as stash",
        Read = _ => List(Answers(), DateTime.UtcNow),
        NothingFound = typed => typed.Length > 0 ? $"Nothing found for \"{typed}\"."
            : GitProgram.Find() is null ? "Git isn't installed. It is on git-scm.com, and Kitbelt finds it after a restart."
            : "No repositories found. Kitbelt looks in your user folder and close to the top of your drives.",
    };

    internal static IReadOnlyList<ListSection> List(IReadOnlyList<GitAnswer> answers, DateTime now)
    {
        ListSection[] sections =
        [
            Section("needs", "Needs you", answer => answer.State is { NeedsYou: true }),
            Section("unread", "Can't be read", answer => answer.State is null),
            Section("done", "All done", answer => answer.State is { NeedsYou: false }) with
            {
                Note = "The time is when Git was last used in it",
            },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];

        ListSection Section(string id, string name, Func<GitAnswer, bool> isIn) =>
            new(id, name,
            [
                .. answers
                    .Where(isIn)
                    .OrderByDescending(answer => answer.Found.LastUsed ?? DateTime.MinValue)
                    .ThenBy(answer => answer.Found.Project.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(answer => Row(answer, now)),
            ]);
    }

    private static IReadOnlyList<GitAnswer> Answers()
    {
        lock (OneAtATime)
        {
            if (_restUntil is { } time && Stopwatch.GetTimestamp() < time)
            {
                return _last;
            }

            var start = Stopwatch.GetTimestamp();
            _last = GitProgram.Find() is { } git ? Ask(git) : [];

            var rest = Math.Clamp(Stopwatch.GetElapsedTime(start).TotalSeconds * RestTimes, ShortestRest.TotalSeconds, LongestRest.TotalSeconds);
            _restUntil = Stopwatch.GetTimestamp() + (long)(rest * Stopwatch.Frequency);
            return _last;
        }
    }

    private static IReadOnlyList<GitAnswer> Ask(GitProgram git)
    {
        var found = ProjectFolders.Known();
        var known = found.Select(project => project.Project.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Somewhere else, a project is known only while something runs in it.
        FoundProject[] all =
        [
            .. found,
            .. Snapshot.Take().Projects
                .Where(running => known.Add(running.Project.Folder))
                .Select(running => new FoundProject(running.Project, ProjectFolders.LastUsed(running.Project.Folder))),
        ];

        var answers = new GitAnswer[all.Length];
        var next = -1;

        Task.WaitAll(Enumerable.Range(0, Math.Min(AtTheSameTime, all.Length)).Select(_ => OwnThread.Run(() =>
        {
            while (Interlocked.Increment(ref next) is var at && at < all.Length)
            {
                answers[at] = Ask(git, all[at]);
            }
        })));

        // Asked only when something is wrong, because every start of Git takes a moment.
        return answers.Any(answer => answer.State is null) && git.IsTooOld()
            ? [.. all.Select(project => new GitAnswer(project, null, $"Kitbelt needs Git {GitProgram.Oldest} or later."))]
            : answers;
    }

    internal static GitAnswer Ask(GitProgram git, FoundProject project)
    {
        try
        {
            return new(project, GitReader.Read(git, project.Project.Folder), null);
        }
        catch (Exception problem) when (problem is GitProblem or IOException or UnauthorizedAccessException or Win32Exception)
        {
            return new(project, null, problem.Message);
        }
    }

    private static ListRow Row(GitAnswer answer, DateTime now)
    {
        var project = answer.Found.Project;
        var state = answer.State;

        return new(project.Folder, project.Name)
        {
            Mark = state is null ? null : Needs(state),
            Detail = state is null ? $"{answer.Problem} {project.Folder}" : About(state, project.Folder),
            Value = ProjectsTool.Ago(answer.Found.LastUsed, now),
            Main = OpenAction.ForFolder("Open folder", project.Folder),
            More =
            [
                new DoAction("Open in the terminal", () => OpenTerminal(project)),
                .. state?.WebPage is { } page ? [new OpenAction("Open its page on the web", page)] : Array.Empty<RowAction>(),
                .. state?.Branch is { } branch ? [new CopyAction("Copy the name of the branch", branch)] : Array.Empty<RowAction>(),
                new CopyAction("Copy its path", project.Folder),
                new ShowAction("Show it in Projects", ProjectsTool.Tool.Id, project.Name),
            ],
        };
    }

    private static ActionResult OpenTerminal(Project project) =>
        TerminalWindow.Open(project.Folder) is { } problem ? new(problem, Worked: false) : new("The terminal opens.", Worked: true);

    /// <summary>Such as "3 changed, 2 not pushed", or null when nothing is left to do.</summary>
    private static string? Needs(GitState state)
    {
        string?[] parts =
        [
            state.Unfinished is { } what ? $"{what} not finished" : null,
            state.Conflicts > 0 ? Count(state.Conflicts, "conflict") : null,
            state.Changed > 0 ? $"{Text(state.Changed)} changed" : null,
            state.NotPushed > 0 ? $"{Text(state.NotPushed)} not pushed" : null,
            state.Loose > 0 ? $"{Count(state.Loose, "commit")} on no branch" : null,
            state.OtherBranches.Count > 0 ? $"{Count(state.OtherBranches.Count, "other branch", "other branches")} not pushed" : null,
            state.Stashes > 0 ? Count(state.Stashes, "stash", "stashes") : null,
        ];

        return state.NeedsYou ? string.Join(", ", parts.Where(part => part is not null)) : null;
    }

    /// <summary>Such as "main in C:\code\shop, 4 to pull as of the last fetch".</summary>
    private static string About(GitState state, string folder)
    {
        string?[] parts =
        [
            $"{state.Branch ?? "No branch"} in {folder}",
            !state.HasRemote ? "only on this PC" : state.NotPushed > 0 && state.IsOnlyHere ? "this branch is only on this PC" : null,
            state.ToPull > 0 ? $"{Text(state.ToPull)} to pull as of the last fetch" : null,
            state.OtherBranches.Count > 0 ? $"also not pushed: {Names(state.OtherBranches)}" : null,
        ];

        return string.Join(", ", parts.Where(part => part is not null));
    }

    private static string Names(IReadOnlyList<string> names) =>
        // "And 1 more" is no shorter than the name.
        names.Count <= MostNames + 1
            ? string.Join(", ", names)
            : $"{string.Join(", ", names.Take(MostNames))} and {Text(names.Count - MostNames)} more";

    private static string Count(int count, string one, string? more = null) => count == 1 ? $"1 {one}" : $"{Text(count)} {more ?? one + "s"}";

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
