using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Recorder;

/// <summary>Runs a command, and shows what it started, what took the time and what it left running.</summary>
public static class RunRecorderTool
{
    // A build can start thousands. The others are only counted.
    private const int MostRows = 12;

    public static ListTool Tool { get; } = new()
    {
        Id = "run-recorder",
        Name = "Run recorder",
        Description = "See what a command started and left running",
        Group = ToolGroups.Projects,
        Icon = "\uE7C8",
        OtherWords = ["record command", "child processes", "trace", "profile command", "leftover processes"],
        SearchHint = "Search by command, program or folder",
        // The recordings are in the memory of the app.
        IsOnlyForApp = true,
        New = new("Record a command", () => Draft(LastFolder(), canChoose: true)),
        Read = _ => List(Recordings.Shared.Read(), DateTime.UtcNow, DateTime.Now - DateTime.UtcNow),
        NothingFound = typed => typed.Length == 0
            ? "Nothing recorded yet. \"Record a command\" runs one in a window of its own, such as npm run build."
            : $"Nothing found for \"{typed}\".",
    };

    /// <summary>For other tools that show projects.</summary>
    internal static RowAction NewFor(Project project) => new EditAction("Record a command", () => Draft(project.Folder, canChoose: false));

    private static string LastFolder() => Recordings.Shared.Read() is [var last, ..] ? last.Folder : "";

    private static TextDraft Draft(string folder, bool canChoose) =>
        new(canChoose ? "Record a command" : $"Record a command in {Path.GetFileName(folder)}", folder, @"Such as C:\code\shop", "", (typed, command) =>
            Start(command, canChoose ? typed : folder))
        {
            CanBeNamed = canChoose,
            NameTitle = "Folder",
            LineName = "Command",
            TextHint = "npm run build",
            SaveName = "Run",
            Done = "It runs in a window of its own. This list shows what it starts.",
        };

    private static string? Start(string typed, string place)
    {
        var command = typed.Trim();
        var folder = place.Trim().Trim('"').Trim();

        return command.Length == 0 ? "Type a command."
            : !Path.IsPathFullyQualified(folder) || !Directory.Exists(folder) ? "Type the full path of a folder that is there."
            : Recordings.Shared.Start(command, folder);
    }

    /// <param name="toLocal">What to add for the time on the clock.</param>
    internal static IReadOnlyList<ListSection> List(IReadOnlyList<Recorded> recordings, DateTime now, TimeSpan toLocal) =>
        [.. recordings.Select(recording => Section(recording, now, toLocal))];

    private static ListSection Section(Recorded recording, DateTime now, TimeSpan toLocal)
    {
        var id = recording.Id.ToString(CultureInfo.InvariantCulture);
        var isDone = recording.Ended is not null;
        var running = recording.Processes.Where(process => process.Ended is null).ToArray();
        var ended = recording.Processes.Where(process => process.Ended is not null).OrderByDescending(process => process.Busy).ToArray();
        var shown = ended.Take(MostRows).ToArray();
        var others = ended.Skip(MostRows).ToArray();
        var count = recording.Processes.Count;

        var counted = count switch { 0 => "It started no other program", 1 => "1 program", _ => $"{count:N0} programs" };
        var left = running.Length > 0 ? $", {running.Length:N0} {(isDone ? "still running" : "running")}" : "";

        return new(id, string.Create(CultureInfo.CurrentCulture, $"{Path.GetFileName(Path.TrimEndingDirectorySeparator(recording.Folder))}, {recording.Started + toLocal:t}"),
        [
            new($"{id} command", recording.Command)
            {
                Mark = !isDone ? "runs now" : recording.Code != 0 ? $"ended with {recording.Code}" : null,
                Detail = recording.Folder,
                Value = Time((recording.Ended ?? now) - recording.Started),
                Main = new DoAction("Run again", () => Recordings.Shared.Start(recording.Command, recording.Folder) is { } problem
                    ? new(problem, Worked: false)
                    : new("It runs in a window of its own.", Worked: true)),
                More =
                [
                    new CopyAction("Copy the command", recording.Command),
                    OpenAction.ForFolder("Open its folder", recording.Folder),
                    new DoAction("Remove from this list", () =>
                    {
                        Recordings.Shared.Forget(recording.Id);
                        return new("It is off the list. What it started goes on.", Worked: true);
                    }),
                ],
            },
            .. running.OrderBy(process => process.Started).Select(process => Row(id, process, now, isDone ? "still running" : "running")),
            .. shown.Select(process => Row(id, process, now, null)),
            .. others.Length == 0 ? Array.Empty<ListRow>() :
            [
                new($"{id} others", $"{others.Length:N0} more")
                {
                    Detail = string.Join(", ", others.GroupBy(process => NameOf(process)).OrderByDescending(group => group.Count())
                        .Select(group => group.Count() == 1 ? group.Key : $"{group.Key} ({group.Count():N0})")),
                },
            ],
        ])
        {
            Note = counted + left,
        };
    }

    private static ListRow Row(string id, RecordedProcess process, DateTime now, string? state)
    {
        var name = NameOf(process);

        return new(string.Create(CultureInfo.InvariantCulture, $"{id} {process.Id} {process.Started.Ticks}"), name)
        {
            Mark = state,
            Detail = process.Command is { } command ? CommandText.Short(command) : null,
            Value = $"{Time(process.Busy)} of work in {Time((process.Ended ?? now) - process.Started)}",
            Main = state is null ? null : PortsTool.End(new RunningProcess(process.Id, name, process.Started)),
            More =
            [
                .. process.Command is null ? Array.Empty<RowAction>() : [new CopyAction("Copy its command", process.Command)],
                .. state is null ? Array.Empty<RowAction>() :
                [
                    new ShowAction("Show in Ports and processes", PortsTool.Tool.Id, process.Id.ToString(CultureInfo.InvariantCulture)),
                ],
            ],
        };
    }

    private static string NameOf(RecordedProcess process) => process.Name ?? "over too quickly";

    /// <summary>Such as 0.4 s, 12 s, 3 min 5 s or 2 hours 10 minutes.</summary>
    internal static string Time(TimeSpan time) => time.TotalSeconds switch
    {
        < 0 => "0 s",
        < 10 and var seconds => string.Create(CultureInfo.InvariantCulture, $"{seconds:0.#} s"),
        < 60 and var seconds => string.Create(CultureInfo.InvariantCulture, $"{(int)seconds} s"),
        < 3600 => string.Create(CultureInfo.InvariantCulture, $"{time.Minutes} min {time.Seconds} s"),
        _ => TimeText.Of((int)time.TotalMinutes),
    };
}
