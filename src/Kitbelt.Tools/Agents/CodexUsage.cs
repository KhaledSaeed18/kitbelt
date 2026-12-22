using System.Text.Json;

namespace Kitbelt.Tools.Agents;

/// <summary>Codex writes how many tokens a session has used so far, after each answer and now and then again.</summary>
internal sealed class CodexUsage
{
    private readonly UsageLogs<Log> _logs = new(path => new Log(path));
    private readonly UsageLogs<Log> _archived = new(path => new Log(path));

    public IEnumerable<AgentAnswer> Read(string folder, DateTime since) =>
        _logs.Read(Path.Combine(folder, "sessions"), "rollout-*.jsonl", since)
            .Concat(_archived.Read(Path.Combine(folder, "archived_sessions"), "rollout-*.jsonl", since))
            .SelectMany(log => log.Value.Answers);

    private sealed class Log(string path) : UsageLog(path)
    {
        // A session that goes on from another one begins with a copy of it, all written at once and with new
        // times. No answer of its own comes that early.
        private static readonly TimeSpan CopyTime = TimeSpan.FromSeconds(1);

        private readonly List<AgentAnswer> _answers = [];

        // A session has a second log when it was taken back to an earlier point.
        private readonly string _name = Path.GetFileName(path);

        private DateTime _started;
        private TokenUse _before;

        public override IEnumerable<AgentAnswer> Answers => _answers;

        protected override void Take(ReadOnlySpan<byte> line)
        {
            var isStart = Folder is null && line.IndexOf("\"session_meta\""u8) >= 0;

            if ((!isStart && line.IndexOf("\"token_count\""u8) < 0)
                || ReadObject(line) is not { } entry
                || !entry.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object
                || TimeOf(entry) is not { } time)
            {
                return;
            }

            if (isStart && entry.TextOf("type") == "session_meta")
            {
                Folder = AgentFiles.Folder(payload.TextOf("cwd"));
                _started = time;
            }
            else if (payload.TextOf("type") == "token_count"
                && payload.TryGetProperty("info", out var info)
                && info.ValueKind == JsonValueKind.Object
                && UseIn(info, "total_token_usage") is { } total)
            {
                // The first total can include that of the session it goes on from. And after the memory of a
                // session was cut down, some versions count from the start again.
                var use = _before == default || total.In < _before.In || total.Out < _before.Out || total.Cached < _before.Cached
                    ? UseIn(info, "last_token_usage") ?? total
                    : new TokenUse(total.In - _before.In, total.Out - _before.Out, total.Cached - _before.Cached);

                _before = total;

                if (use != default && time >= _started + CopyTime)
                {
                    _answers.Add(new AgentAnswer($"codex {_name} {_answers.Count}", "Codex", Folder, time, use));
                }
            }
        }

        private static TokenUse? UseIn(JsonElement info, string name)
        {
            if (!info.TryGetProperty(name, out var use) || use.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            // Here the cache is a part of the input.
            var cached = use.NumberOf("cached_input_tokens") ?? 0;
            return new TokenUse(Math.Max(0, (use.NumberOf("input_tokens") ?? 0) - cached), use.NumberOf("output_tokens") ?? 0, cached);
        }
    }
}
