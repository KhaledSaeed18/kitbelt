using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Notes;
using Kitbelt.Tools.Ports;
using Kitbelt.Tools.Recorder;
using Kitbelt.Tools.Start;

namespace Kitbelt.Tools.Projects;

/// <summary>Shows the projects on this PC, and what runs in each one.</summary>
public static class ProjectsTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "projects",
        Name = "Projects",
        Description = "Your projects, and what runs in each one",
        Group = ToolGroups.Projects,
        Icon = "\uE8B7",
        OtherWords = ["workspace", "git repository", "repository list", "folders", "my projects"],
        SearchHint = "Search by name, folder, program or port",
        Read = _ =>
        {
            var start = StartProjectTool.Actions();
            return List(Snapshot.Take(), ProjectFolders.Known(), DateTime.UtcNow, project => [start(project), RunRecorderTool.NewFor(project), NotesTool.NewFor(project)]);
        },
        NothingFound = typed => typed.Length == 0
            ? "No projects found. A project is a folder with a Git repository, in your user folder or close to the top of a drive."
            : $"Nothing found for \"{typed}\".",
    };

    /// <param name="others">What other tools offer for a project.</param>
    internal static IReadOnlyList<ListSection> List(
        Snapshot snapshot, IReadOnlyList<FoundProject> found, DateTime now, Func<Project, IReadOnlyList<RowAction>> others)
    {
        var running = snapshot.Projects.Select(project => project.Project.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);

        ListSection[] sections =
        [
            new("running", "Running",
            [
                .. snapshot.Projects
                    .OrderBy(project => PortsOf(project).Count == 0)
                    .ThenBy(project => project.Project.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(project => project.Project.Folder, StringComparer.OrdinalIgnoreCase)
                    .Select(project => Row(project, others)),
            ]),
            new("idle", "Nothing running",
            [
                .. found
                    .Where(project => !running.Contains(project.Project.Folder))
                    .OrderByDescending(project => project.LastUsed ?? DateTime.MinValue)
                    .ThenBy(project => project.Project.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(project => Row(project, now, others)),
            ])
            {
                Note = "The time is when Git was last used in it",
            },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListRow Row(RunningProject running, Func<Project, IReadOnlyList<RowAction>> others)
    {
        var project = running.Project;
        var ports = PortsOf(running);

        return new ListRow(project.Folder, project.Name)
        {
            Mark = PortsTool.Describe(ports),
            Detail = $"{Programs(running.Processes)} in {project.Folder}",
            Value = $"{PortsTool.Megabytes(running.Memory):N0} MB",
            Numbers = [.. ports.Select(port => port.Number)],
            Main = Open(project),
            More =
            [
                .. others(project),
                new ShowAction("Show its processes", PortsTool.Tool.Id, project.Name),
                .. PortsTool.Addresses(ports),
                CopyPath(project),
            ],
        };
    }

    private static ListRow Row(FoundProject found, DateTime now, Func<Project, IReadOnlyList<RowAction>> others) =>
        new(found.Project.Folder, found.Project.Name)
        {
            Detail = found.Project.Folder,
            Value = Ago(found.LastUsed, now),
            Main = Open(found.Project),
            More = [.. others(found.Project), CopyPath(found.Project)],
        };

    /// <summary>Such as "2 hours ago".</summary>
    internal static string? Ago(DateTime? time, DateTime now) =>
        // A clock that was wrong once can leave a time in the future.
        time is { } known ? At(known < now ? known : now).From(At(now)) : null;

    private static Moment At(DateTime time) => new(new DateTimeOffset(time).ToUnixTimeSeconds(), 0);

    private static OpenAction Open(Project project) => OpenAction.ForFolder("Open folder", project.Folder);

    private static CopyAction CopyPath(Project project) => new("Copy its path", project.Folder);

    private static IReadOnlyList<OpenPort> PortsOf(RunningProject running) =>
        PortsTool.Distinct(running.Ports, withUdp: false);

    /// <summary>What runs, such as "node, claude (2), bash and 3 more". What holds a port comes first.</summary>
    private static string Programs(IReadOnlyList<RunningProcess> processes)
    {
        const int maxNames = 4;

        var names = processes
            .GroupBy(process => process.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(same => same.All(process => process.Ports.All(port => port.Protocol != PortProtocol.Tcp)))
            .ThenByDescending(same => same.Sum(process => process.Memory))
            .Select(same => same.Count() == 1 ? same.Key : string.Create(CultureInfo.InvariantCulture, $"{same.Key} ({same.Count()})"))
            .ToArray();

        // "And 1 more" is no shorter than the name.
        return names.Length <= maxNames + 1
            ? string.Join(", ", names)
            : string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", names[..maxNames])} and {names.Length - maxNames} more");
    }
}
