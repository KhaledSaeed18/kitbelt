using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Claude Code writes a line for each part of an answer, and repeats the tokens of the whole answer in all of
/// them. When a session is continued in a new one, the lines are copied.
/// </summary>
internal sealed class ClaudeUsage
{
    private const string Agents = @"\subagents\";

    private readonly UsageLogs<Log> _logs = new(path => new Log(path));

    public IEnumerable<AgentAnswer> Read(string folder, DateTime since)
    {
        var logs = _logs.Read(Path.Combine(folder, "projects"), "*.jsonl", since);

        foreach (var (path, log) in logs)
        {
            // An agent that a session started may work in another folder, but it belongs to that session.
            var agents = path.IndexOf(Agents, StringComparison.OrdinalIgnoreCase);
            var session = agents < 0 ? null : logs.GetValueOrDefault(path[..agents] + ".jsonl");

            foreach (var answer in log.Answers)
            {
                yield return answer with { Folder = session?.Folder ?? log.Folder };
            }
        }
    }

    private sealed class Log(string path) : UsageLog(path)
    {
        private readonly Dictionary<string, AgentAnswer> _answers = [];

        public override IEnumerable<AgentAnswer> Answers => _answers.Values;

        protected override void Take(ReadOnlySpan<byte> line)
        {
            var isAnswer = line.IndexOf("\"usage\":{"u8) >= 0 && line.IndexOf("\"type\":\"assistant\""u8) >= 0;

            // Most lines are of no interest, and reading them would take most of the time.
            if ((!isAnswer && (Folder is not null || line.IndexOf("\"cwd\":"u8) < 0)) || ReadObject(line) is not { } entry)
            {
                return;
            }

            Folder ??= AgentFiles.Folder(entry.TextOf("cwd"));

            if (isAnswer
                && entry.TextOf("type") == "assistant"
                && entry.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.Object
                && message.TryGetProperty("usage", out var usage)
                && usage.ValueKind == JsonValueKind.Object
                && (message.TextOf("id") ?? entry.TextOf("uuid")) is { } id
                && TimeOf(entry) is { } time)
            {
                var use = new TokenUse(
                    (usage.NumberOf("input_tokens") ?? 0) + (usage.NumberOf("cache_creation_input_tokens") ?? 0),
                    usage.NumberOf("output_tokens") ?? 0,
                    usage.NumberOf("cache_read_input_tokens") ?? 0);

                _answers[id] = new AgentAnswer($"claude {id}", "Claude Code", null, time, use);
            }
        }
    }
}
