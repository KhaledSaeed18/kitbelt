using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Agents;

/// <summary>Shows which session of an AI agent waits for the user, works or is idle.</summary>
public static class SessionsTool
{
    private const string AlertMe = "alert";
    private const string NeedsMe = "When a session needs me";
    private const string AlsoDone = "When a session needs me or is done";
    private const string Never = "Never";

    // They remember what they have read. The page and the alerts may ask at the same time.
    private static readonly Lock OneAtATime = new();
    private static readonly CodexSessions Codex = new();
    private static readonly OpenCodeSessions OpenCode = new();

    public static ListTool Tool { get; } = new()
    {
        Id = "agent-sessions",
        Command = "sessions",
        Name = "Sessions",
        Description = "Which agent needs you, works or is idle",
        Group = ToolGroups.Agents,
        Icon = "\uE8BD",
        OtherWords = ["claude code", "codex", "opencode", "agent status", "waiting agent"],
        SearchHint = "Search by name, agent or folder",
        Options = [new(AlertMe, "Alert me", NeedsMe, AlsoDone, Never) { IsOnlyForApp = true }],
        Read = _ =>
        {
            var programs = Programs.Take();
            return List(Find(programs, DateTime.UtcNow), programs, DateTime.UtcNow);
        },
        NothingFound = typed => typed.Length == 0
            ? "No agent is open. Sessions of Claude Code, Codex and OpenCode show up here by themselves."
            : $"Nothing found for \"{typed}\".",
        Watch = options =>
        {
            if (options[AlertMe] == Never)
            {
                return null;
            }

            var alerts = new SessionAlerts(options[AlertMe] == AlsoDone);
            return () => AgentFolders.Find().Exist() ? alerts.Next(Find(Programs.Take(), DateTime.UtcNow), DateTime.UtcNow) : null;
        },
    };

    private static AgentSession[] Find(Programs programs, DateTime now)
    {
        var folders = AgentFolders.Find();

        lock (OneAtATime)
        {
            return
            [
                .. ClaudeSessions.Read(folders.Claude, programs)
                    .Concat(Codex.Read(folders.Codex, programs, now))
                    .Concat(OpenCode.Read(folders.OpenCode, programs, now)),
            ];
        }
    }

    internal static IReadOnlyList<ListSection> List(IReadOnlyList<AgentSession> sessions, Programs programs, DateTime now) =>
    [
        .. sessions
            .Once()
            .GroupBy(session => session.State)
            .Select(same => new ListSection(
                same.Key.ToString(),
                same.Key switch
                {
                    AgentState.NeedsYou => "Needs you",
                    AgentState.Working => "Working",
                    _ => "Idle",
                },
                [.. same.OrderByDescending(session => session.Since).Select(session => ToRow(session, programs, now))])),
    ];

    /// <summary>
    /// Such as "Claude Code: input needed, in C:\code\shop". The folder is last, because it can be cut off.
    /// </summary>
    internal static string Describe(AgentSession session) =>
        session is { State: AgentState.NeedsYou, Reason: { } reason }
            ? $"{session.Agent}: {reason}{(session.Folder is { } place ? $", in {place}" : "")}"
            : $"{session.Agent}{(session.Folder is { } folder ? $" in {folder}" : "")}";

    private static ListRow ToRow(AgentSession session, Programs programs, DateTime now)
    {
        var actions = Actions(session, programs).ToArray();

        return new ListRow(session.Id, session.Title)
        {
            Detail = Describe(session),
            Value = now - session.Since < TimeSpan.FromMinutes(1) ? "just now" : At(session.Since).From(At(now)),
            Main = actions.FirstOrDefault(),
            More = [.. actions.Skip(1)],
        };
    }

    private static IEnumerable<RowAction> Actions(AgentSession session, Programs programs)
    {
        if (session.Process is { } process && programs.WindowOf(process) is not 0 and var window)
        {
            yield return new DoAction("Show", () => ProgramWindow.Show(window)
                ? new ActionResult("Its window is in front now.", Worked: true)
                : new ActionResult("Windows didn't bring its window to the front. It may be closed.", Worked: false));
        }

        if (session.Folder is { } folder)
        {
            yield return OpenAction.ForFolder("Open folder", folder);
            yield return new CopyAction("Copy its path", folder);
            yield return new ShowAction("Show its processes", PortsTool.Tool.Id, Path.GetFileName(folder));
        }
    }

    private static Moment At(DateTime time) => new(new DateTimeOffset(time).ToUnixTimeSeconds(), 0);
}
