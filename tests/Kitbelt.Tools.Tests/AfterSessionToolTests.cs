using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class AfterSessionToolTests : IDisposable
{
    private const string Shop = @"C:\code\shop";
    private static readonly DateTime Start = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private readonly AgentFolder _files = new();

    public void Dispose() => _files.Dispose();

    [Fact]
    public void Reads_the_commands_of_Claude_Code()
    {
        _files.Write(@"projects\C--code-shop\one.jsonl", """
            {"type":"user","cwd":"C:\\code\\shop","timestamp":"2026-12-27T12:00:00Z","message":{"role":"user","content":"hello"}}
            {"type":"ai-title","aiTitle":"Fix the cart"}
            {"type":"assistant","timestamp":"2026-12-27T12:00:01Z","message":{"content":[{"type":"tool_use","id":"a","name":"Bash","input":{"command":"npm test\n"}}]}}
            {"type":"user","timestamp":"2026-12-27T12:00:09Z","message":{"content":[{"type":"tool_result","tool_use_id":"a","is_error":true,"content":"secret"}]}}
            {"type":"assistant","timestamp":"2026-12-27T12:00:10Z","message":{"content":[{"type":"tool_use","id":"b","name":"Read","input":{"file_path":"x","command":"\"name\":\"Bash\""}}]}}
            {"type":"assistant","timestamp":"2026-12-27T12:00:11Z","message":{"content":[{"type":"tool_use","id":"c","name":"PowerShell","input":{"command":"dir"}}]}}

            """);
        _files.Write(@"projects\C--code-shop\one\subagents\agent-1.jsonl", """
            {"type":"assistant","cwd":"C:\\code\\shop\\web","timestamp":"2026-12-27T12:00:05Z","message":{"content":[{"type":"tool_use","id":"d","name":"Bash","input":{"command":"git log"}}]}}

            """);

        var run = Assert.Single(AfterSessionTool.Since([.. new ClaudeCommands().Read(_files.PathOf("."), DateTime.UnixEpoch)], Start));

        Assert.Equal(("Fix the cart", "Claude Code"), (run.Title, run.Agent));
        Assert.StartsWith(Shop, run.Folder);
        Assert.Equal(
            [
                new AgentCommand("a", "npm test", Start.AddSeconds(1), Start.AddSeconds(9), Failed: true),
                new AgentCommand("d", "git log", Start.AddSeconds(5), null, Failed: false),
                new AgentCommand("c", "dir", Start.AddSeconds(11), null, Failed: false),
            ],
            run.Commands);
    }

    [Fact]
    public void Reads_the_commands_of_Codex()
    {
        _files.Write(@"sessions\2026\12\27\rollout-1.jsonl", $$$"""
            {"type":"session_meta","payload":{"id":"1","cwd":"C:\\code\\shop"}}
            {"type":"event_msg","payload":{"type":"item_completed","item":{"type":"CommandExecution","id":"a","command":["pwsh","-Command","npm ci"],"exit_code":1},"started_at_ms":{{{Milliseconds(0)}}},"completed_at_ms":{{{Milliseconds(4)}}}}}

            """);

        var run = Assert.Single(new CodexCommands().Read(_files.PathOf("."), DateTime.UnixEpoch));

        Assert.Equal((Shop, "shop"), (run.Folder, run.Title));
        Assert.Equal([new AgentCommand("a", "npm ci", Start, Start.AddSeconds(4), Failed: true)], run.Commands);
    }

    [Fact]
    public void Counts_the_commands_of_a_continued_session_once()
    {
        var old = Run("old", Command("a", 0, 1), Command("b", 2, 3));
        var next = Run("new", Command("a", 0, 1), Command("b", 2, 3), Command("c", 100, 101));

        var runs = AfterSessionTool.Since([next, old], Start.AddSeconds(1));

        Assert.Equal(["new: c", "old: b"], runs.Select(run => $"{run.Id}: {string.Join(' ', run.Commands.Select(command => command.Id))}"));
    }

    [Fact]
    public void Finds_only_what_a_command_left_running()
    {
        RunningProcess[] processes =
        [
            Process(1, "explorer", parent: 0, second: -1000, @"C:\Windows"),
            Process(2, "claude", parent: 1, second: -100, Shop),
            Process(3, "node", parent: 2, second: -99, Shop),       // a server of the agent itself, from its start
            Process(4, "node", parent: 900, second: 1, Shop),       // left by the command
            Process(5, "esbuild", parent: 4, second: 60, Shop),     // comes from the one above
            Process(6, "conhost", parent: 4, second: 1, Shop),
            Process(7, "node", parent: 1, second: 1, Shop),         // from a terminal of the user
            Process(8, "node", parent: 900, second: 1, @"C:\code\shopping"),
            Process(9, "node", parent: 900, second: 30, Shop),      // no command ran then
            Process(10, "python", parent: 2, second: 41, @"C:\Temp"), // still belongs to the agent
        ];

        var sections = AfterSessionTool.List(
            [Run("one", Command("a", 0, 5), Command("b", 40, null))], processes, withAll: false, Start.AddSeconds(90));

        var section = Assert.Single(sections);
        Assert.Equal("Claude Code, 2 commands, 2 left running", section.Note);
        Assert.Equal(
            ["node: still running", "python: runs now", "esbuild: still running", "run b: ", "run a: "],
            section.Rows.Select(row => $"{row.Name}: {row.Mark}"));
        Assert.NotNull(Assert.IsType<DoAction>(section.Rows[0].Main).Question);
    }

    [Fact]
    public void Shows_only_the_newest_commands_until_asked_for_all()
    {
        var run = Run("one", [.. Enumerable.Range(1, 30).Select(at => Command($"{at}", at, at))]);

        Assert.Equal("run 30", AfterSessionTool.List([run], [], withAll: false, Start)[0].Rows[0].Name);
        Assert.Equal(5, AfterSessionTool.List([run], [], withAll: false, Start)[0].Rows.Count);
        Assert.Equal(30, AfterSessionTool.List([run], [], withAll: true, Start)[0].Rows.Count);
    }

    private static long Milliseconds(int second) => new DateTimeOffset(Start.AddSeconds(second)).ToUnixTimeMilliseconds();

    private static AgentRun Run(string id, params AgentCommand[] commands) => new(id, "Claude Code", id, Shop, commands);

    private static AgentCommand Command(string id, double from, double? to) =>
        new(id, $"run {id}", Start.AddSeconds(from), to is { } end ? Start.AddSeconds(end) : null, Failed: false);

    private static RunningProcess Process(int id, string name, int parent, double second, string folder) =>
        new(id, name, Start.AddSeconds(second)) { Parent = parent, Folder = folder };
}
