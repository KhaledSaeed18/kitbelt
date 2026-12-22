using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>Shows how many tokens the AI agents used, per day and per project.</summary>
public static class UsageTool
{
    private const string Period = "period";
    private const string Week = "The last 7 days";
    private const string Today = "Today";
    private const string Month = "The last 30 days";
    private const string Everything = "As far back as there are logs";

    // Copies of a project that Claude Code makes, to work on several things at a time.
    private const string Worktrees = @"\.claude\worktrees\";

    // They remember what they have read.
    private static readonly Lock OneAtATime = new();
    private static readonly ClaudeUsage Claude = new();
    private static readonly CodexUsage Codex = new();
    private static readonly OpenCodeUsage OpenCode = new();

    public static ListTool Tool { get; } = new()
    {
        Id = "agent-usage",
        Command = "usage",
        Name = "Usage",
        Description = "Tokens per project and per day",
        Group = ToolGroups.Agents,
        Icon = "\uE9D2",
        OtherWords = ["token usage", "cost", "spending", "agent limits"],
        SearchHint = "Search by day, project, folder or agent",
        Options = [new(Period, "Show", Week, Today, Month, Everything)],
        Read = options =>
        {
            var now = DateTime.UtcNow;
            var since = Since(options[Period], now, TimeZoneInfo.Local);
            var projects = new ProjectFinder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

            return List(Find(since), since, now, TimeZoneInfo.Local, projects.Find);
        },
        NothingFound = typed => typed.Length == 0
            ? "No tokens were used in this time. What Claude Code, Codex and OpenCode use shows up here by itself."
            : $"Nothing found for \"{typed}\".",
    };

    private static AgentAnswer[] Find(DateTime since)
    {
        var folders = AgentFolders.Find();

        lock (OneAtATime)
        {
            return
            [
                .. Claude.Read(folders.Claude, since)
                    .Concat(Codex.Read(folders.Codex, since))
                    .Concat(OpenCode.Read(folders.OpenCode, since)),
            ];
        }
    }

    /// <summary>The start of the first day that counts, in UTC.</summary>
    internal static DateTime Since(string period, DateTime now, TimeZoneInfo zone)
    {
        var days = period switch
        {
            Today => 1,
            Month => 30,
            Everything => 0,
            _ => 7,
        };

        if (days == 0)
        {
            // OpenCode and the files can't tell earlier times.
            return DateTime.UnixEpoch;
        }

        var midnight = DateTime.SpecifyKind(DayOf(now, zone).AddDays(1 - days).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);

        // In some places the clocks change at midnight, and that hour doesn't exist.
        while (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(30);
        }

        return TimeZoneInfo.ConvertTimeToUtc(midnight, zone);
    }

    internal static IReadOnlyList<ListSection> List(
        IEnumerable<AgentAnswer> answers, DateTime since, DateTime now, TimeZoneInfo zone, Func<string, Project?> findProject)
    {
        // Some answers are only a note of the agent itself, without a model.
        var counted = answers.DistinctBy(answer => answer.Id).Where(answer => answer.Time >= since && answer.Use != default).ToArray();

        if (counted.Length == 0)
        {
            return [];
        }

        var today = DayOf(now, zone);
        var places = counted
            .Select(answer => answer.Folder)
            .Distinct()
            .ToDictionary(folder => folder ?? "", folder => PlaceOf(folder, findProject));

        return
        [
            new("days", "Per day",
            [
                .. counted
                    .GroupBy(answer => DayOf(answer.Time, zone))
                    .OrderByDescending(day => day.Key)
                    .Select(day => ToRow(day.Key.ToString("O", CultureInfo.InvariantCulture), NameOf(day.Key, today), null, [.. day])),
            ])
            {
                Note = $"{TokenUse.Short(Sum(counted).New)} tokens in all",
            },
            new("projects", "Per project",
            [
                .. counted
                    .GroupBy(answer => places[answer.Folder ?? ""] ?? "", StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(project => Sum(project).New)
                    .Select(project => project.Key.Length == 0
                        ? ToRow("no folder", "Without a folder", null, [.. project])
                        : ToRow(project.Key, Path.GetFileName(project.Key) is { Length: > 0 } name ? name : project.Key, project.Key, [.. project])),
            ]),
        ];
    }

    private static ListRow ToRow(string id, string name, string? folder, AgentAnswer[] answers)
    {
        var use = Sum(answers);
        var agents = answers.Select(answer => answer.Agent).Distinct().Order(StringComparer.Ordinal);

        return new ListRow(id, name)
        {
            Value = TokenUse.Short(use.New),
            Detail = $"{TokenUse.Short(use.In)} in, {TokenUse.Short(use.Out)} out, {TokenUse.Short(use.Cached)} from the cache, "
                + string.Join(" and ", agents)
                + (folder is null ? "" : $" in {folder}"),
            Main = folder is null ? null : OpenAction.ForFolder("Open folder", folder),
            More = folder is null ? [] : [new CopyAction("Copy its path", folder)],
        };
    }

    private static string? PlaceOf(string? folder, Func<string, Project?> findProject)
    {
        if (folder is null)
        {
            return null;
        }

        var copy = folder.IndexOf(Worktrees, StringComparison.OrdinalIgnoreCase);
        var place = copy < 0 ? folder : folder[..copy];

        return findProject(place)?.Folder ?? place;
    }

    private static string NameOf(DateOnly day, DateOnly today) =>
        day == today ? "Today"
        : day == today.AddDays(-1) ? "Yesterday"
        : day.ToString(day.Year == today.Year ? "dddd, MMMM d" : "dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);

    private static DateOnly DayOf(DateTime time, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time, zone));

    private static TokenUse Sum(IEnumerable<AgentAnswer> answers) =>
        answers.Aggregate(default(TokenUse), (sum, answer) => sum + answer.Use);
}
