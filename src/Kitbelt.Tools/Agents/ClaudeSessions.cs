using System.Globalization;
using System.Text.Json;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Claude Code keeps a small file for each session that runs, named after its process, and writes into it
/// whether it works, waits or is idle.
/// </summary>
internal static class ClaudeSessions
{
    public static IEnumerable<AgentSession> Read(string folder, Programs programs)
    {
        var sessions = Path.Combine(folder, "sessions");

        if (!Directory.Exists(sessions))
        {
            yield break;
        }

        // Next to them are keys, which are none of Kitbelt's business.
        foreach (var path in Directory.EnumerateFiles(sessions, "*.json"))
        {
            if (Path.GetFileNameWithoutExtension(path).All(char.IsAsciiDigit) && ReadFile(path) is { } file && ToSession(file, programs) is { } session)
            {
                yield return session;
            }
        }
    }

    private static JsonElement? ReadFile(string path)
    {
        try
        {
            return AgentFiles.ReadObject(AgentFiles.ReadAll(path));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // The session ended in this moment.
            return null;
        }
    }

    private static AgentSession? ToSession(JsonElement file, Programs programs)
    {
        // A spare one waits to become a session, and a daemon serves others.
        var isSession = !(file.TryGetProperty("spare", out var spare) && spare.ValueKind == JsonValueKind.True)
            && file.TextOf("kind")?.StartsWith("daemon", StringComparison.Ordinal) != true;

        // After a crash the file stays, and Windows gives the number to another process.
        if (!isSession
            || file.NumberOf("pid") is not (> 0 and <= int.MaxValue and var id)
            || programs.Find((int)id) is not { } program
            || (file.TextOf("procStart") is { } start && start != program.Started.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture)))
        {
            return null;
        }

        var folder = AgentFiles.Folder(file.TextOf("cwd"));
        var since = file.NumberOf("statusUpdatedAt") ?? file.NumberOf("startedAt");

        return new AgentSession(
            $"claude {file.TextOf("sessionId") ?? id.ToString(CultureInfo.InvariantCulture)}",
            "Claude Code",
            file.TextOf("status") switch
            {
                "waiting" => AgentState.NeedsYou,
                "busy" or "shell" => AgentState.Working,
                _ => AgentState.Idle,
            },
            AgentFiles.Short(file.TextOf("name") ?? Path.GetFileName(folder) ?? "Claude Code"),
            folder,
            AgentFiles.FromMilliseconds(since) ?? program.Started)
        {
            Reason = file.TextOf("waitingFor"),
            Process = program.Id,
        };
    }
}
