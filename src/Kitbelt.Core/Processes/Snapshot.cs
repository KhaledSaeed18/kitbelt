namespace Kitbelt.Core.Processes;

/// <summary>A project with everything that runs in it.</summary>
public sealed record RunningProject(Project Project, IReadOnlyList<RunningProcess> Processes)
{
    public long Memory => Processes.Sum(process => process.Memory);

    public IEnumerable<OpenPort> Ports => Processes.SelectMany(process => process.Ports);
}

/// <summary>What runs on this PC at one moment.</summary>
public sealed class Snapshot(IReadOnlyList<RunningProcess> processes)
{
    public IReadOnlyList<RunningProcess> Processes { get; } = processes;

    /// <summary>The projects in which something runs, by name.</summary>
    public IReadOnlyList<RunningProject> Projects { get; } =
    [
        .. processes
            .Where(process => process.Project is not null)
            .GroupBy(process => process.Project!.Folder, StringComparer.OrdinalIgnoreCase)
            .Select(group => new RunningProject(group.First().Project!, [.. group]))
            .OrderBy(running => running.Project.Name, StringComparer.CurrentCultureIgnoreCase),
    ];

    /// <summary>Takes a few hundredths of a second, so call it outside the thread of the window.</summary>
    public static Snapshot Take()
    {
        var projects = new ProjectFinder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var ports = PortTable.Read().ToLookup(port => port.ProcessId);

        return new Snapshot([.. ProcessTable.Read().Select(Describe)]);

        RunningProcess Describe(ProcessEntry entry)
        {
            var details = ProcessDetails.Read(entry.Id);

            return new RunningProcess(entry.Id, entry.Name, entry.Started)
            {
                Parent = entry.Parent,
                Memory = entry.Memory,
                IsProtected = details is null,
                Folder = details?.Folder,
                Command = details?.Command,
                Project = details?.Folder is { } folder ? projects.Find(folder) : null,
                Ports = [.. ports[entry.Id]],
            };
        }
    }
}
