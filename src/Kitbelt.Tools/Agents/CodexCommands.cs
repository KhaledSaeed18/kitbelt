using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>Codex writes a line for each command that is over, with its times and the number it ended with.</summary>
internal sealed class CodexCommands
{
    private readonly AgentLogs<Log> _logs = new(path => new Log(path));

    public IEnumerable<AgentRun> Read(string folder, DateTime since) =>
        _logs.Read(Path.Combine(folder, "sessions"), "rollout-*.jsonl", since).Select(log => new AgentRun(
            $"codex {Path.GetFileNameWithoutExtension(log.Key)}",
            "Codex",
            AgentFiles.Short(Path.GetFileName(log.Value.Folder) ?? "Codex"),
            log.Value.Folder,
            [.. log.Value.Commands]));

    private sealed class Log(string path) : AgentLog(path)
    {
        private readonly List<AgentCommand> _commands = [];

        public IEnumerable<AgentCommand> Commands => _commands;

        protected override void Take(ReadOnlySpan<byte> line)
        {
            var isStart = Folder is null && line.IndexOf("\"session_meta\""u8) >= 0;

            if ((!isStart && line.IndexOf("\"CommandExecution\""u8) < 0)
                || ReadObject(line) is not { } entry
                || !entry.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (isStart)
            {
                Folder = AgentFiles.Folder(payload.TextOf("cwd"));
            }
            else if (payload.TryGetProperty("item", out var item)
                && item.TextOf("type") == "CommandExecution"
                && item.TextOf("id") is { } id
                && AgentFiles.FromMilliseconds(payload.NumberOf("started_at_ms")) is { } started
                && item.TryGetProperty("command", out var command)
                && command.ValueKind == JsonValueKind.Array)
            {
                // The shell and its options come first, and then what it was told.
                var words = command.EnumerateArray().Where(word => word.ValueKind == JsonValueKind.String).Select(word => word.GetString()!).ToArray();

                if (words.Length > 0)
                {
                    _commands.Add(new(
                        id, words[^1].Trim(), started, AgentFiles.FromMilliseconds(payload.NumberOf("completed_at_ms")), item.NumberOf("exit_code") is not (null or 0)));
                }
            }
        }
    }
}
