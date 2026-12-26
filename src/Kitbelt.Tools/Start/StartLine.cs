using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Start;

internal enum StartKind
{
    /// <summary>Runs in a terminal, so what it writes can be seen and Ctrl+C ends it.</summary>
    Command,

    /// <summary>A command that only opens a window of its own.</summary>
    Editor,
    Address,
    Folder,
}

/// <summary>One of the things that belong to a project, as the user wrote it down.</summary>
internal sealed record StartLine(StartKind Kind, string Text)
{
    // What they are typed as. All of them open a window and are done.
    private static readonly HashSet<string> Editors = new(StringComparer.OrdinalIgnoreCase)
    {
        "zed", "code", "code-insiders", "cursor", "windsurf", "codium", "subl", "notepad++", "devenv", "rider", "rider64",
        "webstorm", "webstorm64", "idea", "idea64", "pycharm", "pycharm64", "phpstorm", "phpstorm64", "studio", "studio64",
    };

    // A name can also come with its ending.
    private static readonly string[] Endings = [".exe", ".cmd", ".bat", ""];

    /// <param name="project">The folder of the project.</param>
    public static IReadOnlyList<StartLine> ReadAll(IEnumerable<string> lines, string project) =>
        [.. lines.Select(line => Read(line, project))];

    private static StartLine Read(string line, string project)
    {
        if (Uri.TryCreate(line, UriKind.Absolute, out var address) && address.Scheme is "http" or "https")
        {
            return new(StartKind.Address, address.AbsoluteUri);
        }

        var path = line.Trim('"');

        // Without a dot or a drive in front it is a command, also when a folder has the same name.
        if ((path.StartsWith('.') || Path.IsPathFullyQualified(path)) && Directory.Exists(Path.Combine(project, path)))
        {
            return new(StartKind.Folder, Path.GetFullPath(path, project));
        }

        return new(Editors.Contains(Program(line)) ? StartKind.Editor : StartKind.Command, line);
    }

    /// <summary>The name of the program at the start of a line, without its folder and ending.</summary>
    private static string Program(string line)
    {
        var first = Split(line).First;

        // More than one command in a line is for a terminal.
        return line.AsSpan().ContainsAny('&', '|', '>') ? ""
            : Path.GetExtension(first).ToLowerInvariant() is ".exe" or ".cmd" or ".bat" ? Path.GetFileNameWithoutExtension(first)
            : Path.GetFileName(first);
    }

    /// <summary>The line with the full path of its program, as the PATH says, or null when there is none with that name.</summary>
    public static string? Installed(string line)
    {
        var (first, after) = Split(line);

        // Whoever writes a folder means that one.
        return first.AsSpan().ContainsAny('\\', '/') ? line
            : Endings.Select(ending => ProgramFile.Find(first + ending)).FirstOrDefault(path => path is not null) is { } found ? $"\"{found}\"{after}"
            : null;
    }

    private static (string First, string After) Split(string line)
    {
        var end = line.StartsWith('"') ? line.IndexOf('"', 1) + 1 : line.IndexOf(' ');
        return end <= 0 ? (line.Trim('"'), "") : (line[..end].Trim('"'), line[end..]);
    }
}
