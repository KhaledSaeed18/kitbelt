namespace Kitbelt.Core.Processes;

/// <summary>A process, with only what Windows tells at once.</summary>
/// <param name="Parent">The number of the process that started it, which may have ended since.</param>
public sealed record RunningProgram(int Id, string Name, DateTime Started, int Parent);

/// <summary>
/// What runs at one moment. It costs less than a <see cref="Snapshot"/>, because a folder or a window is
/// looked up only for those that are asked about.
/// </summary>
public sealed class Programs(
    IReadOnlyList<RunningProgram> programs, Func<int, string?> folderOf, Func<IReadOnlyDictionary<int, nint>> windows)
{
    private readonly Dictionary<int, RunningProgram> _byId = programs.ToDictionary(program => program.Id);
    private readonly Dictionary<int, string?> _folders = [];
    private readonly Lazy<IReadOnlyDictionary<int, nint>> _windows = new(windows);

    public static Programs Take() => new(
        [.. ProcessTable.Read().Select(entry => new RunningProgram(entry.Id, entry.Name, entry.Started, entry.Parent))],
        id => ProcessDetails.Read(id)?.Folder,
        ProgramWindow.All);

    public RunningProgram? Find(int id) => _byId.GetValueOrDefault(id);

    /// <summary>The newest one with this name that works in the folder.</summary>
    public RunningProgram? Find(string name, string folder) => In(name, folder).MaxBy(program => program.Started);

    /// <summary>How many programs with this name work in the folder.</summary>
    public int Count(string name, string folder) => In(name, folder).Count();

    /// <summary>
    /// The window that shows a program: its own, or that of the terminal or editor it was started in. Zero
    /// when there is none.
    /// </summary>
    public nint WindowOf(int id)
    {
        for (var program = Find(id); program is not null; program = ParentOf(program))
        {
            // Explorer starts most programs, but its windows show folders.
            if (program.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (_windows.Value.TryGetValue(program.Id, out var window))
            {
                return window;
            }
        }

        return 0;
    }

    private IEnumerable<RunningProgram> In(string name, string folder) =>
        programs.Where(program => program.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(FolderOf(program.Id), folder, StringComparison.OrdinalIgnoreCase));

    /// <summary>A parent is always older. A younger process only has the number of one that ended.</summary>
    private RunningProgram? ParentOf(RunningProgram program) =>
        Find(program.Parent) is { } parent && parent.Id != program.Id && parent.Started <= program.Started ? parent : null;

    private string? FolderOf(int id) =>
        _folders.TryGetValue(id, out var folder) ? folder : _folders[id] = folderOf(id);
}
