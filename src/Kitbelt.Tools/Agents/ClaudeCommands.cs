using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Claude Code writes a line when it starts a command, and one with the answer. Of the answer, only the time and
/// whether it failed are kept.
/// </summary>
internal sealed class ClaudeCommands
{
    private const string Agents = @"\subagents\";

    private readonly AgentLogs<Log> _logs = new(path => new Log(path));

    public IEnumerable<AgentRun> Read(string folder, DateTime since)
    {
        // What an agent of a session ran belongs to that session.
        var sessions = _logs.Read(Path.Combine(folder, "projects"), "*.jsonl", since)
            .GroupBy(
                log => log.Key.IndexOf(Agents, StringComparison.OrdinalIgnoreCase) is >= 0 and var at ? log.Key[..at] + ".jsonl" : log.Key,
                log => log.Value,
                StringComparer.OrdinalIgnoreCase);

        foreach (var session in sessions)
        {
            var place = session.Select(log => log.Folder).FirstOrDefault(found => found is not null);
            var title = session.Select(log => log.Title).FirstOrDefault(found => found is not null);

            yield return new AgentRun(
                $"claude {Path.GetFileNameWithoutExtension(session.Key)}",
                "Claude Code",
                AgentFiles.Short(title ?? Path.GetFileName(place) ?? "Claude Code"),
                place,
                [.. session.SelectMany(log => log.Commands)]);
        }
    }

    private sealed class Log(string path) : AgentLog(path)
    {
        private readonly Dictionary<string, AgentCommand> _commands = [];
        private string? _given;

        public IEnumerable<AgentCommand> Commands => _commands.Values;

        /// <summary>The name from the user counts more than the one that Claude Code made.</summary>
        public string? Title { get => _given ?? field; private set; }

        protected override void Take(ReadOnlySpan<byte> line)
        {
            var isStart = line.IndexOf("\"type\":\"tool_use\""u8) >= 0
                && (line.IndexOf("\"name\":\"Bash\""u8) >= 0 || line.IndexOf("\"name\":\"PowerShell\""u8) >= 0);
            var isEnd = line.IndexOf("\"type\":\"tool_result\""u8) >= 0;
            var isTitle = line.IndexOf("\"customTitle\":"u8) >= 0 || line.IndexOf("\"aiTitle\":"u8) >= 0;

            // Most lines are of no interest, and reading them would take most of the time.
            if ((!isStart && !isEnd && !isTitle && (Folder is not null || line.IndexOf("\"cwd\":"u8) < 0)) || ReadObject(line) is not { } entry)
            {
                return;
            }

            Folder ??= AgentFiles.Folder(entry.TextOf("cwd"));

            switch (entry.TextOf("type"))
            {
                case "custom-title":
                    _given = entry.TextOf("customTitle") ?? _given;
                    break;

                case "ai-title":
                    Title = entry.TextOf("aiTitle") ?? Title;
                    break;

                case "assistant" when isStart && TimeOf(entry) is { } time:
                    foreach (var part in PartsOf(entry))
                    {
                        if (part.TextOf("type") == "tool_use"
                            && part.TextOf("name") is "Bash" or "PowerShell"
                            && part.TextOf("id") is { } id
                            && part.TryGetProperty("input", out var input)
                            && input.TextOf("command") is { } command)
                        {
                            _commands.TryAdd(id, new(id, command.Trim(), time, null, Failed: false));
                        }
                    }

                    break;

                case "user" when isEnd && TimeOf(entry) is { } time:
                    foreach (var part in PartsOf(entry))
                    {
                        if (part.TextOf("tool_use_id") is { } id && _commands.TryGetValue(id, out var command))
                        {
                            var failed = part.TryGetProperty("is_error", out var error) && error.ValueKind == JsonValueKind.True;
                            _commands[id] = command with { Ended = time, Failed = failed };
                        }
                    }

                    break;
            }
        }

        private static IEnumerable<JsonElement> PartsOf(JsonElement entry) =>
            entry.TryGetProperty("message", out var message)
            && message.ValueKind == JsonValueKind.Object
            && message.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.Array
                ? content.EnumerateArray()
                : [];
    }
}
