using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Disk;

/// <summary>Finds what was installed or built in projects, and can be again.</summary>
internal static class Leftovers
{
    // Deep enough for packages\shop\node_modules and src\Shop.Web\bin.
    private const int MaxDepth = 3;

    private const string Installed = "Installing the packages of the project brings them back.";
    private const string Built = "The next build makes it again.";

    // A folder counts only next to a file that says what it is made from.
    private static readonly (string Folder, string[] MadeFrom, string Return)[] Kinds =
    [
        ("node_modules", ["package.json"], Installed),
        (".next", ["package.json"], Built),
        (".nuxt", ["package.json"], Built),
        (".svelte-kit", ["package.json"], Built),
        (".turbo", ["package.json"], Built),
        (".parcel-cache", ["package.json"], Built),
        ("bin", ["*.csproj", "*.fsproj", "*.vbproj"], Built),
        ("obj", ["*.csproj", "*.fsproj", "*.vbproj"], Built),
        ("target", ["Cargo.toml", "pom.xml"], Built),
        ("build", ["build.gradle", "build.gradle.kts", "pubspec.yaml"], Built),
        (".gradle", ["build.gradle", "build.gradle.kts", "settings.gradle", "settings.gradle.kts"], Built),
        (".dart_tool", ["pubspec.yaml"], Built),
    ];

    public static IReadOnlyList<DiskPlace> In(IEnumerable<FoundProject> projects) =>
        [.. projects.SelectMany(project => In(project.Project.Folder))];

    internal static IReadOnlyList<DiskPlace> In(string project)
    {
        var found = new List<DiskPlace>();
        Look(project, MaxDepth);
        return found;

        void Look(string folder, int depth)
        {
            DirectoryInfo[] inside;

            try
            {
                // What is behind a link belongs to somebody else.
                inside = [.. new DirectoryInfo(folder).EnumerateDirectories().Where(entry => (entry.Attributes & FileAttributes.ReparsePoint) == 0)];
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (var entry in inside)
            {
                if (Kinds.FirstOrDefault(kind => kind.Folder.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)) is { Folder: not null } kind)
                {
                    if (kind.MadeFrom.SelectMany(name => Directory.EnumerateFiles(folder, name)).FirstOrDefault() is { } file)
                    {
                        found.Add(new(entry.Name, entry.FullName, kind.Return) { MadeFrom = file, Project = project });
                    }
                }
                else if (depth > 0 && entry.Name[0] != '.')
                {
                    Look(entry.FullName, depth - 1);
                }
            }
        }
    }
}
