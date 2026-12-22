using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public class SessionsToolTests
{
    private const string Shop = @"C:\code\shop";
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Programs Running = new(
        [new(7, "claude", Now, 0), new(8, "codex", Now, 0)],
        _ => null,
        () => new Dictionary<int, nint> { [7] = 70 });

    private static readonly AgentSession Waiting =
        Session("claude a", AgentState.NeedsYou, "Fix the cart", 5) with { Reason = "input needed", Process = 7 };

    [Fact]
    public void Shows_first_what_needs_you()
    {
        var sections = List(
            Session("i", AgentState.Idle, "Idle", 90),
            Session("w1", AgentState.Working, "Older", 9),
            Session("w2", AgentState.Working, "Newer", 0),
            Waiting);

        Assert.Equal(
            ["Needs you: Fix the cart, 5 minutes ago", "Working: Newer, just now; Older, 9 minutes ago", "Idle: Idle, 1 hour ago"],
            sections.Select(section => $"{section.Name}: {string.Join("; ", section.Rows.Select(row => $"{row.Name}, {row.Value}"))}"));
    }

    [Fact]
    public void Tells_what_a_session_waits_for()
    {
        Assert.Equal(@"Claude Code: input needed, in C:\code\shop", Row(Waiting).Detail);
        Assert.Equal(@"Claude Code in C:\code\shop", Row(Waiting with { State = AgentState.Working }).Detail);
        Assert.Equal("Claude Code", Row(Waiting with { Folder = null, Reason = null }).Detail);
    }

    [Fact]
    public void Shows_the_window_when_there_is_one()
    {
        string[] others = ["Copy its path", "Show its processes"];

        var withWindow = Row(Waiting);
        Assert.Equal("Show", withWindow.Main?.Name);
        Assert.Equal(["Open folder", .. others], withWindow.More.Select(action => action.Name));

        var without = Row(Waiting with { Process = 8 });
        Assert.Equal(new OpenAction("Open folder", Shop + @"\"), without.Main);
        Assert.Equal(others, without.More.Select(action => action.Name));

        Assert.Null(Row(Waiting with { Process = null, Folder = null }).Main);
    }

    [Fact]
    public void Shows_a_session_that_is_open_twice_once() =>
        Assert.Equal("Needs you", Assert.Single(List(Waiting with { State = AgentState.Idle }, Waiting)).Name);

    [Fact]
    public void Alerts_once_when_a_session_needs_you()
    {
        var alerts = new SessionAlerts(alsoDone: false);

        Assert.Equal(new Alert("Fix the cart needs you", @"Claude Code: input needed, in C:\code\shop"), alerts.Next([Waiting], Now));
        Assert.Null(alerts.Next([Waiting], Now));
        Assert.Null(alerts.Next([], Now));
        Assert.Null(alerts.Next([Waiting], Now));
        Assert.Null(alerts.Next([Waiting with { State = AgentState.Working }], Now));
        Assert.NotNull(alerts.Next([Waiting], Now));
    }

    [Theory]
    [InlineData(true, 40, "Fix the cart is done")]
    [InlineData(true, 10, null)]
    [InlineData(false, 40, null)]
    public void Alerts_when_long_work_is_done_if_wanted(bool alsoDone, int seconds, string? title)
    {
        var alerts = new SessionAlerts(alsoDone);
        var working = Waiting with { State = AgentState.Working };

        Assert.Null(alerts.Next([working], Now));
        Assert.Null(alerts.Next([working], Now.AddSeconds(seconds / 2)));
        Assert.Equal(title, alerts.Next([Waiting with { State = AgentState.Idle }], Now.AddSeconds(seconds))?.Title);
        Assert.Null(alerts.Next([Waiting with { State = AgentState.Idle }], Now.AddSeconds(seconds + 3)));
    }

    [Theory]
    [InlineData(4, "0 needs you\n1 needs you\n2 needs you\n3 needs you")]
    [InlineData(9, "0 needs you\n1 needs you\n2 needs you\nand 6 more")]
    public void Counts_the_news_that_have_no_room(int count, string text)
    {
        var many = Enumerable.Range(0, count).Select(number => Waiting with { Id = $"claude {number}", Title = $"{number}" }).ToArray();

        Assert.Equal(new Alert($"{count} sessions", text), new SessionAlerts(alsoDone: false).Next(many, Now));
    }

    [Fact]
    public void Tells_once_about_a_session_that_is_open_twice()
    {
        var alerts = new SessionAlerts(alsoDone: false);
        AgentSession[] both = [Waiting, Waiting with { State = AgentState.Idle }];

        Assert.NotNull(alerts.Next(both, Now));
        Assert.Null(alerts.Next(both, Now));
    }

    [Fact]
    public void Is_silent_about_sessions_that_were_idle_from_the_start() =>
        Assert.Null(new SessionAlerts(alsoDone: true).Next([Waiting with { State = AgentState.Idle }], Now));

    [Fact]
    public void Puts_several_news_together()
    {
        var alerts = new SessionAlerts(alsoDone: true);
        var other = Session("codex b", AgentState.Working, new string('x', 100), 3);

        alerts.Next([other], Now);
        var alert = alerts.Next([Waiting, other with { State = AgentState.Idle }], Now.AddMinutes(1));

        Assert.Equal(new Alert("2 sessions", $"Fix the cart needs you\n{new string('x', 45)}… is done"), alert);
    }

    [Fact]
    public void Watches_only_when_wanted()
    {
        static Func<Alert?>? Watch(string choice) => SessionsTool.Tool.Watch!(new Dictionary<string, string> { ["alert"] = choice });

        Assert.Null(Watch("Never"));
        Assert.All(SessionsTool.Tool.Options[0].Choices.Where(choice => choice != "Never"), choice => Assert.NotNull(Watch(choice)));
    }

    private static AgentSession Session(string id, AgentState state, string title, int minutes) =>
        new(id, "Claude Code", state, title, Shop, Now.AddMinutes(-minutes));

    private static IReadOnlyList<ListSection> List(params AgentSession[] sessions) => SessionsTool.List(sessions, Running, Now);

    private static ListRow Row(AgentSession session) => Assert.Single(Assert.Single(List(session)).Rows);
}
