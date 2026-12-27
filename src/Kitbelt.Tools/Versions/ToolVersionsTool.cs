using Kitbelt.Core;

namespace Kitbelt.Tools.Versions;

/// <summary>Shows which versions of the usual programs run in a terminal, and which others are installed.</summary>
public static class ToolVersionsTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "tool-versions",
        Name = "Tool versions",
        Description = "Which Node, Python or .NET runs",
        Group = ToolGroups.System,
        Icon = "\uE7B8",
        OtherWords = ["node version", "python version", "dotnet", "sdk", "nvm", "runtime"],
        SearchHint = "Search by name, version or folder",
        Read = _ => List(ProgramPlaces.PathFolders(), ProgramPlaces.Others(), VersionReader.Read),
        NothingFound = typed => typed.Length == 0 ? "None of the programs that Kitbelt knows is installed." : $"Nothing found for \"{typed}\".",
    };

    /// <param name="ask">Gets a file and the question, and returns the version or null.</param>
    internal static IReadOnlyList<ListSection> List(
        IReadOnlyList<string> folders, IReadOnlyList<InstalledVersion> others, Func<string, string, string?> ask)
    {
        var found = KnownProgram.Languages.Concat(KnownProgram.Others)
            .SelectMany(program => ProgramPlaces.Find(program.Command, folders).Select((file, at) => (Program: program, File: file, IsFirst: at == 0)))
            .ToArray();

        // Each answer takes a moment, and too many at once would slow down everything else.
        var versions = found.AsParallel().AsOrdered().WithDegreeOfParallelism(4)
            .Select(entry => (entry.Program, entry.File, entry.IsFirst, Version: ask(entry.File, entry.Program.Question)))
            .ToArray();

        // The .NET that runs is one of its SDKs.
        var sdk = versions.FirstOrDefault(entry => entry.IsFirst && entry.Program.Command == "dotnet").Version;
        var seen = versions.Select(entry => Path.GetDirectoryName(entry.File)!).ToHashSet(StringComparer.OrdinalIgnoreCase);

        ListSection[] sections =
        [
            Section("languages", "Languages", KnownProgram.Languages),
            Section("others", "Package managers and other tools", KnownProgram.Others),
            new("hidden", "Also installed",
            [
                .. versions
                    .Where(entry => !entry.IsFirst && !(entry.Version is null && IsLinkToStore(entry.File)))
                    .Select(entry => Row(entry.Program.Name, entry.Version, entry.File)),
                .. others
                    .Where(other => !(other.Name == ".NET SDK" && other.Version == sdk))
                    .Where(other => !seen.Contains(other.Folder) && !seen.Contains(Path.Combine(other.Folder, "bin")))
                    .DistinctBy(other => other.Folder, StringComparer.OrdinalIgnoreCase)
                    .Select(other => Row(other.Name, other.Version, other.Folder)),
            ])
            {
                Note = "A terminal starts the ones above",
            },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];

        ListSection Section(string id, string name, IReadOnlyList<KnownProgram> programs) => new(id, name,
        [
            .. versions
                .Where(entry => entry.IsFirst && programs.Contains(entry.Program))
                // Windows has such a link for Python from the start. It only matters when it hides a real one.
                .Where(entry => entry.Version is not null || !IsLinkToStore(entry.File)
                    || versions.Any(other => other.Program == entry.Program && !other.IsFirst)
                    || others.Any(other => other.Name == entry.Program.Name))
                .Select(entry => Row(entry.Program.Name, entry.Version, entry.File)),
        ]);
    }

    private static ListRow Row(string name, string? version, string place)
    {
        var isFile = Path.HasExtension(place) && !Directory.Exists(place);

        return new($"{name} {place}", name)
        {
            Mark = version ?? (IsLinkToStore(place) ? "opens the Microsoft Store" : "gives no answer"),
            Detail = place,
            Main = version is null ? null : new CopyAction("Copy", version),
            More =
            [
                OpenAction.ForFolder("Open its folder", isFile ? Path.GetDirectoryName(place)! : place),
                new CopyAction("Copy its path", place),
            ],
        };
    }

    private static bool IsLinkToStore(string file) =>
        file.Contains(@"\Microsoft\WindowsApps\", StringComparison.OrdinalIgnoreCase);
}
