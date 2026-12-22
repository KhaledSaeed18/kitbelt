using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Projects;

/// <summary>Shows the projects on this PC, and what runs in each one.</summary>
public static class ProjectsTool
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(1);

    // Looking through the folders takes longer than reading what runs, and changes less often.
    private static IReadOnlyList<FoundProject> _found = [];
    private static DateTime _lookedAt;

    public static ListTool Tool { get; } = new()
    {
        Id = "projects",
        Name = "Projects",
        Description = "Your projects, and what runs in each one",
        Group = ToolGroups.Projects,
        Icon = "\uE8B7",
        OtherWords = ["workspace", "git repository", "repository list", "folders", "my projects"],
        SearchHint = "Search by name, folder, program or port",
        Read = _ => List(Snapshot.Take(), Find(), DateTime.UtcNow),
        NothingFound = typed => typed.Length == 0
            ? "No projects found. A project is a folder with a Git repository, in your user folder or close to the top of a drive."
            : $"Nothing found for \"{typed}\".",
    };

    private static IReadOnlyList<FoundProject> Find()
    {
        if (DateTime.UtcNow - _lookedAt is var age && (age > LookEvery || age < TimeSpan.Zero))
        {
            _found = ProjectFolders.Find();
            _lookedAt = DateTime.UtcNow;
        }

        return _found;
    }

    internal static IReadOnlyList<ListSection> List(Snapshot snapshot, IReadOnlyList<FoundProject> found, DateTime now)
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
                    .Select(Row),
            ]),
            new("idle", "Nothing running",
            [
                .. found
                    .Where(project => !running.Contains(project.Project.Folder))
                    .OrderByDescending(project => project.LastUsed ?? DateTime.MinValue)
                    .ThenBy(project => project.Project.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(project => Row(project, now)),
            ])
            {
                Note = "The time is when Git was last used in it",
            },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListRow Row(RunningProject running)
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
                new ShowAction("Show its processes", PortsTool.Tool.Id, project.Name),
                .. PortsTool.Addresses(ports),
                CopyPath(project),
            ],
        };
    }

    private static ListRow Row(FoundProject found, DateTime now) =>
        new(found.Project.Folder, found.Project.Name)
        {
            Detail = found.Project.Folder,
            // A clock that was wrong once can leave a time in the future.
            Value = found.LastUsed is { } time ? At(time < now ? time : now).From(At(now)) : null,
            Main = Open(found.Project),
            More = [CopyPath(found.Project)],
        };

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
