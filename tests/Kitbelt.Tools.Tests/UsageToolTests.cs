using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public class UsageToolTests
{
    private const string Shop = @"C:\code\shop";

    // Late in the evening in Berlin, on Tuesday, December 22.
    private static readonly DateTime Now = new(2026, 12, 22, 22, 30, 0, DateTimeKind.Utc);
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly DateTime LongAgo = Now.AddYears(-2);

    [Fact]
    public void Shows_the_days_from_the_newest_on()
    {
        var days = List(
            Answer("a", 0, 1_200_000, 40_000, 5_000_000),
            // Half past midnight in Berlin, so still the same day there.
            Answer("b", 23, 100, 0, 0),
            Answer("c", 24, 200, 0, 0),
            Answer("d", 49, 300, 0, 0),
            Answer("e", 24 * 365, 400, 0, 0))[0];

        Assert.Equal(("Per day", "1.2M tokens in all"), (days.Name, days.Note));
        Assert.Equal(
            ["Today 1.2M", "Yesterday 200", "Sunday, December 20 300", "Monday, December 22, 2025 400"],
            days.Rows.Select(row => $"{row.Name} {row.Value}"));
        Assert.Equal("1.2M in, 40K out, 5M from the cache, Claude Code", days.Rows[0].Detail);
        Assert.Null(days.Rows[0].Main);
        Assert.Empty(days.Rows[0].More);
    }

    [Fact]
    public void Shows_the_projects_with_the_most_tokens_first()
    {
        var projects = List(
            Answer("a", 0, 10, 0, 0) with { Folder = @"C:\temp" },
            Answer("b", 0, 20, 0, 0),
            Answer("c", 1, 20, 0, 0) with { Folder = @"C:\Code\Shop\src", Agent = "Codex" },
            Answer("d", 2, 20, 0, 0) with { Folder = Shop + @"\.claude\worktrees\new-cart" },
            Answer("e", 2, 5, 0, 0) with { Folder = null },
            Answer("f", 2, 6, 0, 0) with { Folder = @"D:\" })[1];

        Assert.Equal(["shop 60", "temp 10", @"D:\ 6", "Without a folder 5"], projects.Rows.Select(row => $"{row.Name} {row.Value}"));
        Assert.Equal(@"60 in, 0 out, 0 from the cache, Claude Code and Codex in C:\code\shop", projects.Rows[0].Detail);
        Assert.Equal(new OpenAction("Open folder", Shop + @"\"), projects.Rows[0].Main);
        Assert.Equal([new CopyAction("Copy its path", Shop)], projects.Rows[0].More);
    }

    [Fact]
    public void Counts_an_answer_in_two_sessions_once() =>
        Assert.Equal("10", List(Answer("a", 0, 10, 0, 0), Answer("a", 0, 10, 0, 0))[0].Rows[0].Value);

    [Fact]
    public void Shows_nothing_when_nothing_was_used()
    {
        Assert.Empty(List());
        Assert.Empty(List(Answer("a", 0, 0, 0, 0)));
    }

    [Theory]
    [InlineData("The last 7 days", "2026-12-15T23:00")]
    [InlineData("Today", "2026-12-21T23:00")]
    [InlineData("The last 30 days", "2026-11-22T23:00")]
    [InlineData("As far back as there are logs", "1970-01-01T00:00")]
    public void Starts_a_period_at_midnight(string period, string since)
    {
        Assert.Contains(period, UsageTool.Tool.Options[0].Choices);
        Assert.Equal(DateTime.SpecifyKind(DateTime.Parse(since), DateTimeKind.Utc), UsageTool.Since(period, Now, Berlin));
    }

    [Fact]
    public void Leaves_out_answers_from_before() =>
        Assert.Equal(
            "10",
            UsageTool.List([Answer("a", 0, 10, 0, 0), Answer("b", 30, 5, 0, 0)], Now.AddHours(-24), Now, Berlin, FindProject)[0].Rows.Single().Value);

    [Fact]
    public void Copes_with_a_day_that_starts_at_one() =>
        Assert.Equal(
            new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc),
            UsageTool.Since("Today", new DateTime(2026, 4, 24, 12, 0, 0, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo")));

    private static AgentAnswer Answer(string id, int hoursAgo, long read, long written, long cached) =>
        new(id, "Claude Code", Shop, Now.AddHours(-hoursAgo), new TokenUse(read, written, cached));

    private static Project? FindProject(string folder) =>
        folder.StartsWith(Shop, StringComparison.OrdinalIgnoreCase) ? new Project(Shop) : null;

    private static IReadOnlyList<ListSection> List(params AgentAnswer[] answers) =>
        UsageTool.List(answers, LongAgo, Now, Berlin, FindProject);
}
