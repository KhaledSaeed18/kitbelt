using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Agents;

/// <summary>Shows what the sessions of AI agents ran, and what still runs because of them.</summary>
public static class AfterSessionTool
{
    private const string Period = "period";
    private const string Day = "The last 24 hours";
    private const string Week = "The last 7 days";
    private const string Commands = "commands";
    private const string Newest = "The last 5";
    private const string All = "All";
    private const int NewestCount = 5;

    // They remember what they have read.
    private static readonly Lock OneAtATime = new();
    private static readonly ClaudeCommands Claude = new();
    private static readonly CodexCommands Codex = new();

    public static ListTool Tool { get; } = new()
    {
        Id = "after-session",
        Name = "After a session",
        Description = "What an agent ran and left running",
        Group = ToolGroups.Agents,
        Icon = "\uE81C",
        OtherWords = ["agent history", "session summary", "agent commands", "cleanup after agent"],
        SearchHint = "Search by session, command or program",
        Options = [new(Period, "Sessions of", Day, Week), new(Commands, "Commands of each", Newest, All)],
        Read = options =>
        {
            var now = DateTime.UtcNow;
            return List(Find(now.AddDays(options[Period] == Week ? -7 : -1)), Snapshot.Take().Processes, options[Commands] == All, now);
        },
        NothingFound = typed => typed.Length == 0
            ? "No commands in this time. What Claude Code and Codex run shows up here by itself."
            : $"Nothing found for \"{typed}\".",
    };

    private static AgentRun[] Find(DateTime since)
    {
        var folders = AgentFolders.Find();

        lock (OneAtATime)
        {
            return Since([.. Claude.Read(folders.Claude, since), .. Codex.Read(folders.Codex, since)], since);
        }
    }

    /// <summary>The session that ran a command last comes first, and commands are in the order they ran.</summary>
    internal static AgentRun[] Since(IReadOnlyList<AgentRun> runs, DateTime since)
    {
        // A session that goes on from another one begins with a copy of it, and those commands count once.
        var seen = new HashSet<string>();

        return
        [
            .. runs
                .OrderBy(run => run.Commands.Select(command => command.Started).DefaultIfEmpty().Max())
                .Select(run => run with
                {
                    Commands = [.. run.Commands.Where(command => command.Started >= since && seen.Add(command.Id)).OrderBy(command => command.Started)],
                })
                .Where(run => run.Commands.Count > 0)
                .Reverse(),
        ];
    }

    internal static IReadOnlyList<ListSection> List(
        IReadOnlyList<AgentRun> runs, IReadOnlyList<RunningProcess> processes, bool withAll, DateTime now)
    {
        var found = LeftRunning.Find(runs, processes).ToLookup(program => program.Run.Id);

        return
        [
            .. runs.Select(run =>
            {
                var running = found[run.Id].OrderBy(program => program.Process.Started).ToArray();
                var left = running.Count(program => program.Command.Ended is not null);
                var shown = run.Commands.Reverse().Take(withAll ? run.Commands.Count : NewestCount);
                var count = run.Commands.Count == 1 ? "1 command" : $"{run.Commands.Count:N0} commands";

                return new ListSection(run.Id, run.Title, [.. running.Select(program => Row(program, now)), .. shown.Select(command => Row(run, command, now))])
                {
                    Note = $"{run.Agent}, {count}, {(left == 0 ? "nothing" : left.ToString("N0", CultureInfo.CurrentCulture))} left running",
                };
            }),
        ];
    }

    private static ListRow Row(LeftProgram left, DateTime now)
    {
        var process = left.Process;
        var ports = PortsTool.Describe(PortsTool.Distinct(process.Ports, withUdp: false));

        return new(string.Create(CultureInfo.InvariantCulture, $"{left.Run.Id} {process.Id} {process.Started.Ticks}"), process.Name)
        {
            // The agent still waits for this one.
            Mark = (left.Command.Ended is null ? "runs now" : "still running") + (ports is null ? "" : $", {ports}"),
            Detail = $"From: {AgentFiles.Short(left.Command.Text)}",
            Value = Ago(process.Started, now),
            Main = PortsTool.End(process),
            More =
            [
                new CopyAction("Copy the command", left.Command.Text),
                new ShowAction("Show in Ports and processes", PortsTool.Tool.Id, process.Id.ToString(CultureInfo.InvariantCulture)),
                .. process.Folder is { } folder ? [OpenAction.ForFolder("Open its folder", folder)] : Array.Empty<RowAction>(),
            ],
        };
    }

    private static ListRow Row(AgentRun run, AgentCommand command, DateTime now) =>
        new($"{run.Id} {command.Id}", AgentFiles.Short(command.Text))
        {
            Mark = command.Failed ? "failed" : null,
            Value = Ago(command.Started, now),
            Main = new CopyAction("Copy", command.Text),
            More = run.Folder is { } folder ? [OpenAction.ForFolder("Open the folder of the session", folder)] : [],
        };

    private static string Ago(DateTime time, DateTime now) =>
        now - time < TimeSpan.FromMinutes(1) ? "just now" : At(time).From(At(now));

    private static Moment At(DateTime time) => new(new DateTimeOffset(time).ToUnixTimeSeconds(), 0);
}
