using System.Globalization;
using System.Runtime.InteropServices;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class AgentSessionsTests : IDisposable
{
    private const string Shop = @"C:\code\shop";
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Started = Now.AddHours(-1);

    private static readonly Programs Running = new(
        [new(7, "claude", Started, 0), new(8, "codex", Started, 0), new(9, "opencode", Started, 0)],
        _ => Shop,
        () => new Dictionary<int, nint>());

    private static readonly Programs Nothing = new([], _ => null, () => new Dictionary<int, nint>());

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("waiting", AgentState.NeedsYou)]
    [InlineData("busy", AgentState.Working)]
    [InlineData("shell", AgentState.Working)]
    [InlineData("idle", AgentState.Idle)]
    [InlineData("something new", AgentState.Idle)]
    public void Reads_the_state_of_claude(string status, object state)
    {
        Claude("7.json", $$"""
            {"pid": 7, "sessionId": "a", "cwd": "C:\\code\\shop", "procStart": "{{Started.ToFileTimeUtc()}}", "kind": "interactive",
             "name": "Fix the  cart", "status": "{{status}}", "waitingFor": "input needed", "statusUpdatedAt": {{Milliseconds(Now)}}}
            """);

        var session = Assert.Single(ClaudeSessions.Read(_folder, Running));

        Assert.Equal(new AgentSession("claude a", "Claude Code", (AgentState)state, "Fix the cart", Shop, Now) { Reason = "input needed", Process = 7 }, session);
    }

    [Theory]
    [InlineData("7.json", """{"pid": 99}""")]
    [InlineData("7.json", """{"pid": 7, "procStart": "12345"}""")]
    [InlineData("7.json", """{"pid": 7, "spare": true}""")]
    [InlineData("7.json", """{"pid": 7, "kind": "daemon-worker"}""")]
    [InlineData("7.json", """{"pid": 7, "name": "ha""")]
    [InlineData("7.json", "[7]")]
    [InlineData("7.json", "")]
    [InlineData("other.json", """{"pid": 7}""")]
    [InlineData("7.abc.key", """{"pid": 7}""")]
    public void Leaves_out_what_is_no_session_of_claude(string name, string content)
    {
        Claude(name, content);

        Assert.Empty(ClaudeSessions.Read(_folder, Running));
    }

    [Fact]
    public void Manages_with_very_little()
    {
        Claude("7.json", """{"pid": 7, "cwd": "C:/code/shop", "name": " ", "statusUpdatedAt": 99999999999999999}""");

        var session = Assert.Single(ClaudeSessions.Read(_folder, Running));

        Assert.Equal(("shop", Shop, Started, AgentState.Idle), (session.Title, session.Folder, session.Since, session.State));
    }

    [Fact]
    public void Survives_a_name_that_ends_in_half_an_emoji()
    {
        Claude("7.json", """{"pid": 7, "cwd": "C:/code/shop", "name": "Fix \ud83d", "status": "busy"}""");

        Assert.Equal("shop", Assert.Single(ClaudeSessions.Read(_folder, Running)).Title);
    }

    [Theory]
    [InlineData("short", "short")]
    [InlineData("exactly 10", "exactly 10")]
    [InlineData("this is too long", "this is to…")]
    [InlineData("a space    after", "a space…")]
    [InlineData("nine char\U0001F600", "nine char…")]
    [InlineData("8 letter\U0001F600!", "8 letter\U0001F600…")]
    public void Cuts_a_long_text(string text, string expected) => Assert.Equal(expected, AgentFiles.Cut(text, 10));

    [Theory]
    [InlineData("task_started", AgentState.Working)]
    [InlineData("task_complete", AgentState.Idle)]
    [InlineData("turn_aborted", AgentState.Idle)]
    public void Reads_the_state_of_codex(string last, object state)
    {
        Codex(Now, Event("task_started", Now.AddMinutes(-9)), Event("task_complete", Now.AddMinutes(-8)), Event(last, Now.AddMinutes(-5)), """{"type":"event_msg","payload":{"type":"token_count"}}""");

        var session = Assert.Single(new CodexSessions().Read(_folder, Nothing, Now));

        Assert.Equal(new AgentSession("codex c1", "Codex", (AgentState)state, "Add a search", Shop, Now.AddMinutes(-5)), session);
    }

    [Fact]
    public void Prefers_the_name_of_a_codex_session()
    {
        Codex(Now, Event("task_complete", Now));
        File.WriteAllText(Path.Combine(_folder, "session_index.jsonl"), """
            {"id":"c1","thread_name":"Old"}
            {"id":"c1","thread_name":"Search page"}
            {"id":"c1","thre
            """);

        Assert.Equal("Search page", Assert.Single(new CodexSessions().Read(_folder, Nothing, Now)).Title);
    }

    [Fact]
    public void Notices_that_codex_goes_on()
    {
        var sessions = new CodexSessions();
        var path = Codex(Now, Event("task_started", Now));
        Assert.Equal(AgentState.Working, Assert.Single(sessions.Read(_folder, Nothing, Now)).State);

        // Codex keeps the file open while it writes.
        using var file = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite));
        file.Write(Event("task_complete", Now.AddSeconds(5)) + "\n");
        file.Flush();
        File.SetLastWriteTimeUtc(path, Now.AddSeconds(5));

        Assert.Equal(AgentState.Idle, Assert.Single(sessions.Read(_folder, Nothing, Now.AddSeconds(6))).State);
    }

    [Fact]
    public void Sees_that_codex_works_when_the_start_is_far_up()
    {
        var line = $$$"""{"type":"response_item","payload":{"type":"message","text":"{{{new string('x', 1000)}}}"}}""";
        Codex(Now, [Event("task_started", Now), .. Enumerable.Repeat(line, 400)]);

        Assert.Equal(AgentState.Working, Assert.Single(new CodexSessions().Read(_folder, Nothing, Now)).State);
    }

    // The minutes since something was written, and whether the program still runs.
    [Theory]
    [InlineData(10, false, AgentState.Working)]
    [InlineData(20, false, AgentState.Idle)]
    [InlineData(20, true, AgentState.Working)]
    [InlineData(40, false, null)]
    [InlineData(40, true, AgentState.Working)]
    [InlineData(1500, true, null)]
    public void Knows_when_a_codex_session_is_over(int minutes, bool isRunning, object? state)
    {
        var written = Now.AddMinutes(-minutes);
        Codex(written, Event("task_started", written));

        Assert.Equal((AgentState?)state, new CodexSessions().Read(_folder, isRunning ? Running : Nothing, Now).SingleOrDefault()?.State);
    }

    [Fact]
    public void Shows_an_old_codex_session_that_goes_on()
    {
        CodexFrom("user", Now, [Event("task_started", Now)], daysAgo: 40);

        Assert.Equal(AgentState.Working, Assert.Single(new CodexSessions().Read(_folder, Nothing, Now)).State);
    }

    [Fact]
    public void Only_the_last_codex_session_of_a_folder_is_open_in_the_program_there()
    {
        var (longAgo, now) = (Now.AddHours(-20), Now.AddMinutes(-1));
        CodexFrom("user", longAgo, [Event("task_started", longAgo)], id: "crashed");
        CodexFrom("user", now, [Event("task_started", now)], id: "open");

        Assert.Equal(["codex open"], new CodexSessions().Read(_folder, Running, Now).Select(session => session.Id));
    }

    [Fact]
    public void Leaves_out_agents_that_codex_started()
    {
        CodexFrom("subagent", Now, [Event("task_started", Now)]);

        Assert.Empty(new CodexSessions().Read(_folder, Nothing, Now));
    }

    [Theory]
    [InlineData(-1, -2, AgentState.Working)]
    [InlineData(-2, -1, AgentState.Idle)]
    [InlineData(-1, null, AgentState.Working)]
    [InlineData(null, null, AgentState.Idle)]
    public void Reads_the_state_of_opencode(int? busy, int? idle, object state)
    {
        OpenCode($"('o1', 'Fix it', 'C:/code/shop', null, null, {Minutes(busy)}, {Minutes(idle)}, {Minutes(-1)})");

        var session = Assert.Single(new OpenCodeSessions().Read(_folder, Running, Now));

        Assert.Equal(((AgentState)state, "Fix it", Shop, 9), (session.State, session.Title, session.Folder, session.Process));
        Assert.Equal(Now.AddMinutes(-1), session.Since);
    }

    [Fact]
    public void Leaves_out_opencode_sessions_that_are_old_archived_or_of_another_agent()
    {
        OpenCode(
            $"('o1', 'Old', 'C:/x', null, null, {Minutes(-50)}, {Minutes(-45)}, {Minutes(-45)})",
            $"('o2', 'Archived', 'C:/x', null, 5, {Minutes(-2)}, {Minutes(-1)}, {Minutes(-1)})",
            $"('o3', 'Child', 'C:/x', 'o1', null, {Minutes(-2)}, {Minutes(-1)}, {Minutes(-1)})");

        Assert.Empty(new OpenCodeSessions().Read(_folder, Nothing, Now));
    }

    [Fact]
    public void Survives_a_database_it_does_not_know()
    {
        File.WriteAllText(Path.Combine(_folder, "opencode.db"), "this is no database, but it is long enough to look at");

        Assert.Empty(new OpenCodeSessions().Read(_folder, Nothing, Now));
    }

    [Fact]
    public void Finds_nothing_without_any_agent()
    {
        var missing = Path.Combine(_folder, "missing");

        Assert.Empty(ClaudeSessions.Read(missing, Nothing));
        Assert.Empty(new CodexSessions().Read(missing, Nothing, Now));
        Assert.Empty(new OpenCodeSessions().Read(missing, Nothing, Now));
    }

    private static long Milliseconds(DateTime time) => new DateTimeOffset(time).ToUnixTimeMilliseconds();

    private static string Minutes(int? minutes) =>
        minutes is { } count ? Milliseconds(Now.AddMinutes(count)).ToString(CultureInfo.InvariantCulture) : "null";

    private static string Event(string type, DateTime time) =>
        $$$"""{"timestamp":"{{{time:yyyy-MM-dd'T'HH:mm:ss.fff'Z'}}}","type":"event_msg","payload":{"type":"{{{type}}}"}}""";

    private void Claude(string name, string content) =>
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "sessions")).FullName, name), content);

    private string Codex(DateTime written, params string[] events) => CodexFrom("user", written, events);

    private string CodexFrom(string source, DateTime written, string[] events, int daysAgo = 2, string id = "c1")
    {
        // The folder is that of the day on which the session began.
        var day = Path.Combine([_folder, "sessions", .. Now.ToLocalTime().AddDays(-daysAgo).ToString("yyyy MM dd", CultureInfo.InvariantCulture).Split(' ')]);
        var path = Path.Combine(Directory.CreateDirectory(day).FullName, $"rollout-{id}.jsonl");

        File.WriteAllLines(path,
        [
            $$$"""{"type":"session_meta","payload":{"id":"{{{id}}}","cwd":"C:\\code\\shop","thread_source":"{{{source}}}"}}""",
            """{"type":"response_item","payload":{"type":"message","role":"user","content":[{"type":"input_text","text":"<environment_context>"}]}}""",
            """{"type":"response_item","payload":{"type":"message","role":"user","content":[{"type":"input_text","text":"Add a\nsearch"}]}}""",
            .. events,
        ]);
        File.SetLastWriteTimeUtc(path, written);
        return path;
    }

    private void OpenCode(params string[] rows)
    {
        var status = Open(Path.Combine(_folder, "opencode.db"), out var database);
        Assert.Equal(0, status);

        try
        {
            Assert.Equal(0, Execute(
                database,
                "create table session_v2 (id text, title text, directory text, parent_id text, time_archived int, time_busy int, time_idle int, time_updated int);"
                    + string.Concat(rows.Select(row => $"insert into session_v2 values {row};")),
                0,
                0,
                0));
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
