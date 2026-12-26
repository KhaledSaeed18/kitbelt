using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Ports;
using Kitbelt.Tools.Projects;

namespace Kitbelt.Tools.Start;

/// <summary>Opens the editor, the terminal, the servers and the pages of a project at once.</summary>
public static class StartProjectTool
{
    private const int MostLines = 20;
    private const int LongestLine = 2000;

    // The page and an action may read or write the file at the same time.
    private static readonly Lock OneAtATime = new();

    public static ListTool Tool { get; } = new()
    {
        Id = "start-project",
        Command = "start",
        Name = "Start project",
        Description = "Open editor, terminal and servers at once",
        Group = ToolGroups.Projects,
        Icon = "\uE768",
        OtherWords = ["launch project", "dev server", "open editor", "run project", "open terminal", "vs code"],
        SearchHint = "Search by name, folder or what starts",
        Read = _ => List(ProjectFolders.Known(), File(), DateTime.UtcNow),
        NothingFound = typed => typed.Length == 0
            ? "No projects found. A project is a folder with a Git repository, in your user folder or close to the top of a drive."
            : $"Nothing found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(IReadOnlyList<FoundProject> found, StartFile file, DateTime now)
    {
        lock (OneAtATime)
        {
            var problem = file.Load();
            var projects = found
                .OrderByDescending(project => project.LastUsed ?? DateTime.MinValue)
                .ThenBy(project => project.Project.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(project => (Found: project, Lines: file.LinesOf(project.Project.Folder)))
                .ToLookup(project => project.Lines.Count > 0);

            ListSection[] sections =
            [
                new("problem", "Can't be read",
                    problem is null ? [] : [new("file", "start.json") { Detail = problem, Main = new OpenAction("Open file", file.Path) }]),
                new("ready", "Ready to start", [.. projects[true].Select(project => Row(project.Found, project.Lines, file, now))]),
                new("new", "Nothing chosen yet", [.. projects[false].Select(project => Row(project.Found, [], file, now))]),
            ];

            return [.. sections.Where(section => section.Rows.Count > 0)];
        }
    }

    /// <summary>What another list offers for a project: to start it, or to choose what belongs to it while nothing is chosen.</summary>
    internal static Func<Project, RowAction> Actions()
    {
        lock (OneAtATime)
        {
            var file = File();
            file.Load();

            return project => file.LinesOf(project.Folder) is { Count: > 0 } lines
                ? Start("Start it", project, lines)
                : Choose("Choose what starts", project, [], file);
        }
    }

    private static ListRow Row(FoundProject found, IReadOnlyList<string> lines, StartFile file, DateTime now)
    {
        var project = found.Project;
        var copy = new CopyAction("Copy its path", project.Folder);
        var folder = OpenAction.ForFolder("Open folder", project.Folder);

        return new(project.Folder, project.Name)
        {
            Detail = lines.Count > 0 ? string.Join("   ", lines) : project.Folder,
            Value = ProjectsTool.Ago(found.LastUsed, now),
            Main = lines.Count > 0 ? Start("Start", project, lines) : Choose("Choose", project, lines, file),
            More = lines.Count > 0
                ? [Choose("Change what starts", project, lines, file), folder, copy]
                : [folder, copy],
        };
    }

    private static DoAction Start(string name, Project project, IReadOnlyList<string> lines) =>
        new(name, () =>
        {
            var ports = Snapshot.Take().Projects
                .FirstOrDefault(running => running.Project.Folder.Equals(project.Folder, StringComparison.OrdinalIgnoreCase))?.Ports ?? [];

            // A second server is a common mistake, and hard to notice.
            return PortsTool.Describe(PortsTool.Distinct(ports, withUdp: false)) is { } open
                ? new($"{project.Name} already runs. {open} {(open.Contains(',') ? "are" : "is")} open.", Worked: false) { Next = new("Start anyway", () => Now(project, lines)) }
                : Now(project, lines);
        });

    private static ActionResult Now(Project project, IReadOnlyList<string> lines) =>
        Starter.Start(project, StartLine.ReadAll(lines, project.Folder));

    private static EditAction Choose(string name, Project project, IReadOnlyList<string> lines, StartFile file) =>
        new(name, () => new(
            $"What starts with {project.Name}",
            project.Name,
            "",
            string.Join('\n', lines.Count > 0 ? lines : StartIdeas.For(project.Folder)),
            (_, text) => Save(project, text, file))
        {
            CanBeNamed = false,
            TextName = "A command, a web address or a folder on each line",
            TextHint = "npm run dev",
        });

    internal static string? Save(Project project, string text, StartFile file)
    {
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length > MostLines)
        {
            return $"At most {MostLines} lines fit.";
        }

        if (lines.Any(line => line.Length > LongestLine))
        {
            return $"A line can have {LongestLine} characters.";
        }

        lock (OneAtATime)
        {
            return file.Save(project.Folder, lines);
        }
    }

    private static StartFile File() => new(SettingsFolder.Current);
}
