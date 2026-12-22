using System.Globalization;
using System.Text.Json;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Codex writes a log for each session. A turn runs from "task_started" until "task_complete" or
/// "turn_aborted". That it asks for a permission isn't in there, so such a session shows as working.
/// </summary>
internal sealed class CodexSessions
{
    // The folders are named after the day on which a session began. Most of those that go on began lately,
    // and looking through all folders takes longer.
    private const int DaysBack = 7;
    private static readonly TimeSpan LookEverywhereEvery = TimeSpan.FromMinutes(1);

    // Logs can have many megabytes, and the end tells what happens now.
    private const int StartBytes = 512 * 1024;
    private const int EndBytes = 256 * 1024;

    private const string Logs = "rollout-*.jsonl";

    private readonly Dictionary<string, Log> _logs = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _names = [];
    private DateTime _namesFrom;
    private string[] _older = [];
    private DateTime _lookedEverywhere;

    public IEnumerable<AgentSession> Read(string folder, Programs programs, DateTime now)
    {
        var sessions = Path.Combine(folder, "sessions");
        var paths = new List<string>();

        for (var back = 0; back <= DaysBack; back++)
        {
            var day = now.ToLocalTime().Date.AddDays(-back).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var place = Path.Combine(sessions, day.Replace('/', Path.DirectorySeparatorChar));

            if (Directory.Exists(place))
            {
                paths.AddRange(Directory.EnumerateFiles(place, Logs));
            }
        }

        if (now - _lookedEverywhere >= LookEverywhereEvery && Directory.Exists(sessions))
        {
            _older =
            [
                .. Directory.EnumerateFiles(sessions, Logs, new EnumerationOptions { RecurseSubdirectories = true })
                    .Where(path => SessionAge.IsShown(File.GetLastWriteTimeUtc(path), now, isRunning: true)),
            ];
            _lookedEverywhere = now;
        }

        ReadNames(Path.Combine(folder, "session_index.jsonl"));

        var open = new OpenSessions(programs, "codex");

        // The time in the folder is old while a file is open, so each one is asked itself.
        foreach (var (path, written) in paths.Union(_older)
            .Select(path => (path, File.GetLastWriteTimeUtc(path)))
            .OrderByDescending(log => log.Item2))
        {
            if (!SessionAge.IsShown(written, now, isRunning: true) || ReadLog(path, written) is not { Start: { } start } log)
            {
                continue;
            }

            var (program, isOpen) = open.Of(start.Folder);

            if (!SessionAge.IsShown(written, now, isOpen))
            {
                continue;
            }

            var isWorking = log.IsWorking && SessionAge.MayStillWork(written, now, isOpen);

            yield return new AgentSession(
                $"codex {start.Id}",
                "Codex",
                isWorking ? AgentState.Working : AgentState.Idle,
                AgentFiles.Short(_names.GetValueOrDefault(start.Id) ?? start.Question ?? Path.GetFileName(start.Folder) ?? "Codex"),
                start.Folder,
                log.Since ?? written)
            {
                Process = program?.Id,
            };
        }
    }

    private Log? ReadLog(string path, DateTime written)
    {
        var known = _logs.GetValueOrDefault(path);

        if (known?.Written == written)
        {
            return known;
        }

        try
        {
            // The first question comes a moment after the session began.
            var start = known?.Start?.Question is null ? ReadStart(path) : known.Start;
            var (isWorking, since) = ReadEnd(path);
            return _logs[path] = new Log(written, start, isWorking, since);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return known;
        }
    }

    private static Start? ReadStart(string path)
    {
        var lines = AgentFiles.FirstLines(path, StartBytes);

        if (lines.Length == 0
            || AgentFiles.ReadObject(lines[0]) is not { } first
            || !first.TryGetProperty("payload", out var about)
            || about.TextOf("id") is not { } id
            // An agent that another one started.
            || about.TextOf("thread_source") == "subagent")
        {
            return null;
        }

        return new Start(id, AgentFiles.Folder(about.TextOf("cwd")), lines.Skip(1).Select(QuestionIn).FirstOrDefault(text => text is not null));
    }

    /// <summary>What the user typed. Codex adds messages of its own in between, and those start with a tag.</summary>
    private static string? QuestionIn(string line)
    {
        if (!line.Contains("\"role\":\"user\"", StringComparison.Ordinal)
            || AgentFiles.ReadObject(line) is not { } entry
            || !entry.TryGetProperty("payload", out var message)
            || message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return content.EnumerateArray()
            .Select(part => part.TextOf("text"))
            .FirstOrDefault(text => text is not null && !text.StartsWith('<') && !text.StartsWith("# AGENTS.md", StringComparison.Ordinal));
    }

    private static (bool IsWorking, DateTime? Since) ReadEnd(string path)
    {
        var lines = AgentFiles.LastLines(path, EndBytes);

        for (var index = lines.Length - 1; index >= 0; index--)
        {
            if ((lines[index].Contains("\"task_", StringComparison.Ordinal) || lines[index].Contains("\"turn_aborted\"", StringComparison.Ordinal))
                && AgentFiles.ReadObject(lines[index]) is { } entry
                && entry.TryGetProperty("payload", out var what)
                && what.TextOf("type") is "task_started" or "task_complete" or "turn_aborted")
            {
                var time = DateTimeOffset.TryParse(
                    entry.TextOf("timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
                    ? at.UtcDateTime
                    : (DateTime?)null;

                return (what.TextOf("type") == "task_started", time);
            }
        }

        // The start of a long turn is further up. The end of one would be here.
        return (new FileInfo(path).Length > EndBytes, null);
    }

    /// <summary>The names that sessions got, by themselves or from the user. A later line replaces an earlier one.</summary>
    private void ReadNames(string path)
    {
        try
        {
            if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) is var written && written == _namesFrom)
            {
                return;
            }

            var names = new Dictionary<string, string>();

            foreach (var line in AgentFiles.ReadAll(path).Split('\n'))
            {
                if (AgentFiles.ReadObject(line) is { } entry && entry.TextOf("id") is { } id && entry.TextOf("thread_name") is { } name)
                {
                    names[id] = name;
                }
            }

            (_names, _namesFrom) = (names, written);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // The names from before are good enough until next time.
        }
    }

    private sealed record Start(string Id, string? Folder, string? Question);

    private sealed record Log(DateTime Written, Start? Start, bool IsWorking, DateTime? Since);
}
