using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// OpenCode keeps its sessions in a database, with the times at which each one last became busy and idle.
/// </summary>
internal sealed class OpenCodeSessions
{
    // Agents that another one started have a parent.
    private const string Question = """
        select id, title, directory, time_busy, time_idle, time_updated from session_v2
        where parent_id is null and time_archived is null
        order by time_updated desc limit 50
        """;

    private DateTime _written;
    private IReadOnlyList<string?[]> _rows = [];

    public IEnumerable<AgentSession> Read(string folder, Programs programs, DateTime now)
    {
        var database = Path.Combine(folder, "opencode.db");

        if (!File.Exists(database))
        {
            yield break;
        }

        // What is new stands in a second file first.
        var written = new[] { database, database + "-wal" }.Max(File.GetLastWriteTimeUtc);

        if (written != _written)
        {
            try
            {
                (_rows, _written) = (WindowsDatabase.Read(database, Question), written);
            }
            catch (IOException)
            {
                // It is busy, or from a version that keeps its sessions in another way.
            }
        }

        var open = new OpenSessions(programs, "opencode");

        foreach (var row in _rows)
        {
            var place = AgentFiles.Folder(row[2]);
            var (busy, idle) = (Time(row[3]), Time(row[4]));
            var last = new[] { busy, idle, Time(row[5]) }.Max() ?? DateTime.MinValue;

            var (program, isOpen) = open.Of(place);

            if (row[0] is not { } id || !SessionAge.IsShown(last, now, isOpen))
            {
                continue;
            }

            var isWorking = busy is not null
                && (idle is null || busy > idle)
                && SessionAge.MayStillWork(last, now, isOpen);

            yield return new AgentSession(
                $"opencode {id}",
                "OpenCode",
                isWorking ? AgentState.Working : AgentState.Idle,
                AgentFiles.Short(row[1] is { Length: > 0 } title ? title : Path.GetFileName(place) ?? "OpenCode"),
                place,
                (isWorking ? busy : idle) ?? last)
            {
                Process = program?.Id,
            };
        }
    }

    private static DateTime? Time(string? milliseconds) =>
        long.TryParse(milliseconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var time)
            ? AgentFiles.FromMilliseconds(time)
            : null;
}
