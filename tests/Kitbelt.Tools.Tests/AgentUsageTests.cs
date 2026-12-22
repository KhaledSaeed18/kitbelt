using System.Runtime.InteropServices;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class AgentUsageTests : IDisposable
{
    private const string Shop = @"C:\code\shop";
    private static readonly DateTime Noon = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LongAgo = Noon.AddDays(-7);

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Counts_an_answer_of_claude_once()
    {
        Write("projects/x/s1.jsonl", """{"type":"summary"}""", Prompt(Shop), Claude("m1", 5, 20, 300, 7), Claude("m1", 5, 20, 300, 7), Claude("m2", 1, 0, 9, 2, @"C:\temp"));

        Assert.Equal(
            [
                new AgentAnswer("claude m1", "Claude Code", Shop, Noon, new TokenUse(25, 7, 300)),
                new AgentAnswer("claude m2", "Claude Code", Shop, Noon, new TokenUse(1, 2, 9)),
            ],
            new ClaudeUsage().Read(_folder, LongAgo));
    }

    [Fact]
    public void Counts_what_an_agent_started_for_its_session()
    {
        Write("projects/x/s1.jsonl", Prompt(Shop));
        Write("projects/x/s1/subagents/agent-1.jsonl", Prompt(@"C:\temp"), Claude("m1", 1, 0, 0, 1, @"C:\temp"));
        Write("projects/x/s2/subagents/agent-2.jsonl", Prompt(@"C:\alone"), Claude("m2", 1, 0, 0, 1));

        Assert.Equal([Shop, @"C:\alone"], new ClaudeUsage().Read(_folder, LongAgo).OrderBy(answer => answer.Id).Select(answer => answer.Folder));
    }

    [Theory]
    [InlineData("""{"type":"assistant","message":{"id":"a","usage":{"input_tokens":1""")]
    [InlineData("""{"type":"assistant","message":{"id":"a","usage":{"input_tokens":1}}}""")]
    [InlineData("""{"type":"assistant","timestamp":"soon","message":{"id":"a","usage":{"input_tokens":1}}}""")]
    [InlineData("""{"type":"assistant","timestamp":"\ud83d","cwd":"\ud83d","message":{"id":"a","usage":{"input_tokens":1}}}""")]
    [InlineData("""{"type":"user","text":{"type":"assistant","usage":{"input_tokens":1}},"timestamp":"2026-12-22T12:00:00Z"}""")]
    [InlineData("""[{"type":"assistant","usage":{"input_tokens":1}}]""")]
    [InlineData("")]
    public void Leaves_out_lines_that_are_no_answer(string line)
    {
        Write("projects/x/s1.jsonl", Prompt(Shop), line, Claude("m1", 1, 0, 0, 1));

        Assert.Equal("claude m1", Assert.Single(new ClaudeUsage().Read(_folder, LongAgo)).Id);
    }

    [Fact]
    public void Reads_only_what_is_new()
    {
        var usage = new ClaudeUsage();
        var path = Write("projects/x/s1.jsonl", Prompt(Shop), Claude("m1", 1, 0, 0, 1));
        Assert.Single(usage.Read(_folder, LongAgo));

        // Claude Code is in the middle of a line.
        var next = Claude("m2", 1, 0, 0, 1);
        File.AppendAllText(path, next[..50]);
        Assert.Single(usage.Read(_folder, LongAgo));

        File.AppendAllText(path, next[50..] + "\n");
        Assert.Equal(2, usage.Read(_folder, LongAgo).Count());

        // Another log has this name now, first a longer one and then a shorter one.
        File.WriteAllLines(path, [Prompt(@"C:\new"), Claude("m3", 1, 0, 0, 1), Claude("m4", 1, 0, 0, 1), Claude("m5", 1, 0, 0, 1)]);
        Assert.Equal(["claude m3", "claude m4", "claude m5"], usage.Read(_folder, LongAgo).Select(answer => answer.Id));

        File.WriteAllText(path, Prompt(@"C:\new") + "\n");
        Assert.Empty(usage.Read(_folder, LongAgo));

        File.Delete(path);
        Assert.Empty(usage.Read(_folder, LongAgo));
    }

    [Fact]
    public void Copes_with_lines_that_are_longer_than_what_is_read_at_once()
    {
        var text = new string('x', 3_000_000);
        Write("projects/x/s1.jsonl", Prompt(Shop), $$"""{"type":"user","text":"{{text}}"}""", Claude("m1", 1, 0, 0, 1), Claude("m2", 1, 0, 0, 1));

        Assert.Equal(2, new ClaudeUsage().Read(_folder, LongAgo).Count());
    }

    [Fact]
    public void Leaves_out_logs_that_were_last_written_before()
    {
        var path = Write("projects/x/s1.jsonl", Claude("m1", 1, 0, 0, 1));
        File.SetLastWriteTimeUtc(path, LongAgo.AddDays(-1));

        Assert.Empty(new ClaudeUsage().Read(_folder, LongAgo));
        Assert.Single(new ClaudeUsage().Read(_folder, LongAgo.AddDays(-2)));
    }

    [Fact]
    public void Counts_what_codex_adds_to_its_totals()
    {
        Write(
            "sessions/2026/12/22/rollout-1.jsonl",
            CodexStart(Noon.AddMinutes(-1)),
            Codex(Noon, 100, 60, 5),
            Codex(Noon, 100, 60, 5),
            """{"timestamp":"2026-12-22T12:00:00Z","type":"event_msg","payload":{"type":"token_count","info":null}}""",
            Codex(Noon.AddMinutes(1), 250, 160, 8),
            // It starts to count again, and tells what the last answer took.
            Codex(Noon.AddMinutes(2), 30, 10, 2));

        var answers = new CodexUsage().Read(_folder, LongAgo).ToArray();

        Assert.Equal([new TokenUse(40, 5, 60), new TokenUse(50, 3, 100), new TokenUse(20, 2, 10)], answers.Select(answer => answer.Use));
        Assert.All(answers, answer => Assert.Equal((Shop, "Codex"), (answer.Folder, answer.Agent)));
        Assert.Equal(3, answers.DistinctBy(answer => answer.Id).Count());
    }

    [Fact]
    public void Counts_only_what_is_new_in_a_codex_session_that_goes_on_from_another()
    {
        Write("archived_sessions/rollout-2.jsonl", CodexStart(Noon), Codex(Noon.AddHours(-1), 100, 60, 5), Codex(Noon.AddMinutes(1), 150, 60, 6));

        Assert.Equal(new TokenUse(50, 1, 0), Assert.Single(new CodexUsage().Read(_folder, LongAgo)).Use);
    }

    [Fact]
    public void Counts_a_copied_codex_session_once_when_the_copy_has_new_times()
    {
        Write("sessions/2026/12/22/rollout-1.jsonl", CodexStart(Noon.AddHours(-2)), Codex(Noon.AddHours(-1), 100, 60, 5));
        Write("sessions/2026/12/22/rollout-2.jsonl", CodexStart(Noon), Codex(Noon.AddMilliseconds(3), 100, 60, 5), Codex(Noon.AddMinutes(1), 150, 60, 6));

        Assert.Equal([new TokenUse(40, 5, 60), new TokenUse(50, 1, 0)], Uses());
    }

    [Fact]
    public void Counts_only_the_new_answer_when_the_total_goes_on_from_another_codex_session()
    {
        Write("sessions/2026/12/22/rollout-1.jsonl", CodexStart(Noon.AddHours(-2)), Codex(Noon.AddHours(-1), 9_000, 6_000, 500));
        Write(
            "sessions/2026/12/22/rollout-2.jsonl",
            CodexStart(Noon),
            Codex(Noon.AddMinutes(1), 9_100, 6_060, 505).Replace(
                """
                "last_token_usage":{"input_tokens":9100,"cached_input_tokens":6060,"output_tokens":505}
                """,
                """
                "last_token_usage":{"input_tokens":100,"cached_input_tokens":60,"output_tokens":5}
                """),
            Codex(Noon.AddMinutes(2), 9_150, 6_060, 506));

        Assert.Equal([new TokenUse(3_000, 500, 6_000), new TokenUse(40, 5, 60), new TokenUse(50, 1, 0)], Uses());
    }

    private IEnumerable<TokenUse> Uses() =>
        new CodexUsage().Read(_folder, LongAgo).DistinctBy(answer => answer.Id).OrderBy(answer => answer.Time).Select(answer => answer.Use);

    [Fact]
    public void Reads_the_answers_of_opencode()
    {
        var time = new DateTimeOffset(Noon).ToUnixTimeMilliseconds();
        var old = new DateTimeOffset(LongAgo.AddHours(-1)).ToUnixTimeMilliseconds();
        const string Tokens = """{"tokens":{"input":100,"output":5,"reasoning":7,"cache":{"read":900,"write":20}}}""";

        Database($"""
            create table session_v2 (id text, directory text);
            create table session_message (id text, session_id text, type text, time_created int, data text);
            insert into session_v2 values ('s', 'C:/code/shop');
            insert into session_message values ('a', 's', 'assistant', {time}, '{Tokens}'), ('b', 's', 'user', {time}, '{Tokens}'),
                ('c', 's', 'assistant', {old}, '{Tokens}'), ('d', 's', 'assistant', {time}, 'broken'), ('e', 's', 'assistant', {time}, '[]');
            """);

        Assert.Equal(
            [
                new AgentAnswer("opencode a", "OpenCode", Shop, Noon, new TokenUse(120, 12, 900)),
                new AgentAnswer("opencode e", "OpenCode", Shop, Noon, default),
            ],
            new OpenCodeUsage().Read(_folder, LongAgo));
    }

    [Fact]
    public void Finds_no_usage_without_any_agent()
    {
        Assert.Empty(new ClaudeUsage().Read(_folder, LongAgo));
        Assert.Empty(new CodexUsage().Read(_folder, LongAgo));
        Assert.Empty(new OpenCodeUsage().Read(_folder, LongAgo));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1_000, "1K")]
    [InlineData(8_249, "8.2K")]
    [InlineData(9_960, "10K")]
    [InlineData(310_400, "310K")]
    [InlineData(999_499, "999K")]
    [InlineData(999_600, "1M")]
    [InlineData(1_491_051_576, "1.5B")]
    [InlineData(long.MaxValue, "9223372T")]
    public void Shortens_large_numbers(long count, string text) => Assert.Equal(text, TokenUse.Short(count));

    private static string Prompt(string folder) => $$"""{"type":"user","cwd":"{{folder.Replace(@"\", @"\\")}}"}""";

    private static string Claude(string id, int input, int written, int cached, int output, string folder = Shop) => $$$$"""
        {"type":"assistant","timestamp":"2026-12-22T12:00:00.000Z","cwd":"{{{{folder.Replace(@"\", @"\\")}}}}","message":{"id":"{{{{id}}}}","usage":{"input_tokens":{{{{input}}}},"cache_creation_input_tokens":{{{{written}}}},"cache_read_input_tokens":{{{{cached}}}},"output_tokens":{{{{output}}}} }}}
        """;

    private static string CodexStart(DateTime time) =>
        $$$"""{"timestamp":"{{{time:O}}}","type":"session_meta","payload":{"id":"c1","cwd":"C:\\code\\shop"}}""";

    private static string Codex(DateTime time, int input, int cached, int output)
    {
        var use = $$"""{"input_tokens":{{input}},"cached_input_tokens":{{cached}},"output_tokens":{{output}}}""";
        return $$$"""{"timestamp":"{{{time:O}}}","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{{{use}}},"last_token_usage":{{{use}}} } } }""";
    }

    private string Write(string name, params string[] lines)
    {
        var path = Path.Combine(_folder, name.Replace('/', '\\'));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Concat(lines.Select(line => line + "\n")));
        return path;
    }

    private void Database(string commands)
    {
        Assert.Equal(0, Open(Path.Combine(_folder, "opencode.db"), out var database));

        try
        {
            Assert.Equal(0, Execute(database, commands, 0, 0, 0));
        }
        finally
        {
            _ = Close(database);
        }
    }

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_open")]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out nint database);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_exec")]
    private static extern int Execute(nint database, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, nint callback, nint state, nint message);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_close")]
    private static extern int Close(nint database);
}
