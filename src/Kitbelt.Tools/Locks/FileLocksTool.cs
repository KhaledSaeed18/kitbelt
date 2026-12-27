using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Locks;

/// <summary>Shows which programs use a file or folder, so that it can be deleted or renamed again.</summary>
public static class FileLocksTool
{
    private const string Incomplete = "In a folder this large, programs that run as administrator can be missing.";

    public static ListTool Tool { get; } = new()
    {
        Id = "file-locks",
        Name = "File locks",
        Description = "See what holds a file you can't delete",
        Group = ToolGroups.System,
        Icon = "\uE72E",
        OtherWords = ["locked file", "file in use", "can't delete", "unlock", "locksmith"],
        SearchHint = "Paste the path of a file or folder, or drop one here",
        TakesFiles = true,
        Answer = (typed, _, stop) => Answer(typed, stop),
    };

    private static ListAnswer Answer(string typed, CancellationToken stop)
    {
        if (PathIn(typed) is not { } path)
        {
            return new([], typed.Trim().Length == 0
                ? "You see which programs use the file, or anything in the folder."
                : "This can't be a path.");
        }

        if (!Path.Exists(path))
        {
            return new([], $"There is no file or folder {path}.");
        }

        var use = FileUsers.Of(path, stop);
        return Answer(path, use, use.Users.Count == 0 ? new([]) : Snapshot.Take());
    }

    /// <summary>"Copy as path" in File Explorer puts quotes around it.</summary>
    internal static string? PathIn(string typed)
    {
        var path = typed.Trim().Trim('"').Trim();

        try
        {
            path = path.Length == 0 ? "" : Path.GetFullPath(Environment.ExpandEnvironmentVariables(path));
        }
        catch (ArgumentException)
        {
            return null;
        }

        // A drive keeps its \, because D: alone means something else.
        return path.Length == 0 ? null : Path.TrimEndingDirectorySeparator(path);
    }

    internal static ListAnswer Answer(string path, FileUse use, Snapshot snapshot)
    {
        var processes = snapshot.Processes.ToDictionary(process => process.Id);
        var rows = use.Users
            .Where(user => processes.ContainsKey(user.ProcessId))
            .Select(user => (Process: processes[user.ProcessId], user.Paths))
            .OrderBy(entry => entry.Process.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(entry => entry.Process.Id)
            .ToLookup(entry => entry.Process.IsProtected, entry => Row(path, entry.Process, entry.Paths));

        ListSection[] sections =
        [
            new("users", "Programs that use it", [.. rows[false]]) { Note = use.IsComplete ? path : Incomplete },
            new("protected", "Out of reach", [.. rows[true]])
            {
                Note = "They belong to Windows or run as administrator, so Kitbelt can't end them",
            },
        ];

        return new(
            [.. sections.Where(section => section.Rows.Count > 0)],
            use.IsComplete ? "No program uses it right now." : $"No program uses it right now. {Incomplete}");
    }

    private static ListRow Row(string path, RunningProcess process, IReadOnlyList<string> paths)
    {
        // Ending it would take the taskbar away too.
        var isExplorer = process.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase);
        var number = process.Id.ToString(CultureInfo.InvariantCulture);

        return new(string.Create(CultureInfo.InvariantCulture, $"{process.Id} {process.Started.Ticks}"), process.Name)
        {
            Detail = isExplorer ? "A window of File Explorer shows it. Close that window." : Describe(path, paths, process),
            ExactNumber = process.Id,
            Main = process.IsProtected || isExplorer ? null : PortsTool.End(process),
            More =
            [
                new CopyAction("Copy what it uses", string.Join('\n', paths)),
                new CopyAction($"Copy process number {number}", number),
                new ShowAction("Show in Ports and processes", PortsTool.Tool.Id, number),
            ],
        };
    }

    private static string? Describe(string path, IReadOnlyList<string> paths, RunningProcess process)
    {
        var inside = paths.Where(used => used.Length > path.Length).Select(used => Path.GetRelativePath(path, used)).ToArray();

        return inside switch
        {
            [] when Directory.Exists(path) => "It works in this folder",
            [] => process.Command is { } command ? CommandText.Short(command) : null,
            [var only] => only,
            _ => $"{inside[0]} and {inside.Length - 1:N0} more",
        };
    }
}
