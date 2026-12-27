using System.Globalization;
using Microsoft.Win32;

namespace Kitbelt.Tools.Versions;

/// <summary>An installed program that a terminal doesn't find by its name.</summary>
internal sealed record InstalledVersion(string Name, string Version, string Folder);

/// <summary>Knows where programs are.</summary>
internal static class ProgramPlaces
{
    // Without the others that Windows knows, because a program for developers has none of those.
    private static readonly string[] Endings = [".exe", ".cmd", ".bat"];

    /// <summary>The folders of the PATH, as a terminal gets them that is opened now.</summary>
    public static IReadOnlyList<string> PathFolders() => Folders(
        Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine),
        Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User));

    /// <summary>Those of the PC come before those of the user.</summary>
    internal static IReadOnlyList<string> Folders(params string?[] paths) =>
    [
        .. paths
            .SelectMany(path => (path ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(folder => Path.TrimEndingDirectorySeparator(Environment.ExpandEnvironmentVariables(folder.Trim('"'))))
            .Where(Path.IsPathFullyQualified)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(Directory.Exists),
    ];

    /// <summary>All files with this name. The first one is what runs.</summary>
    public static IReadOnlyList<string> Find(string command, IReadOnlyList<string> folders) =>
    [
        .. folders
            .Select(folder => Endings.Select(ending => Path.Combine(folder, command + ending)).FirstOrDefault(File.Exists))
            .OfType<string>(),
    ];

    /// <summary>What version managers and installers keep next to the one that runs.</summary>
    public static IReadOnlyList<InstalledVersion> Others()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        return
        [
            .. Versions("Node.js", Variable("NVM_HOME") ?? Path.Combine(roaming, "nvm"), "node.exe"),
            .. Versions("Node.js", Path.Combine(Variable("FNM_DIR") ?? Path.Combine(roaming, "fnm"), "node-versions"), @"installation\node.exe"),
            .. Versions("Node.js", Path.Combine(local, @"Volta\tools\image\node"), "node.exe"),
            .. Pythons(),
            .. Versions(".NET SDK", Path.Combine(programs, @"dotnet\sdk"), "dotnet.dll"),
            .. new[] { "Java", "Eclipse Adoptium", "Microsoft", "Zulu", "Amazon Corretto" }
                .SelectMany(maker => Versions("Java", Path.Combine(programs, maker), @"bin\java.exe")),
        ];
    }

    /// <summary>The folders in it that are named after a version, such as v22.3.0 or jdk-21.0.2.</summary>
    internal static IEnumerable<InstalledVersion> Versions(string name, string folder, string file) =>
        Directory.Exists(folder)
            ? new DirectoryInfo(folder).EnumerateDirectories()
                .Where(version => File.Exists(Path.Combine(version.FullName, file)))
                .Select(version => new InstalledVersion(name, VersionText.In(version.Name) ?? version.Name, version.FullName))
                .OrderByDescending(version => version.Version, StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering))
            : [];

    private static string? Variable(string name) =>
        (Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User)
            ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine)) is { Length: > 0 } value ? value : null;

    /// <summary>Every installer of Python writes down where it put it.</summary>
    private static IEnumerable<InstalledVersion> Pythons()
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var all = root.OpenSubKey(@"Software\Python\PythonCore");

            foreach (var name in all?.GetSubKeyNames() ?? [])
            {
                using var version = all!.OpenSubKey(name);
                using var place = version?.OpenSubKey("InstallPath");

                if (place?.GetValue(null) is string { Length: > 0 } folder && File.Exists(Path.Combine(folder, "python.exe")))
                {
                    yield return new("Python", version!.GetValue("Version") as string ?? name, Path.TrimEndingDirectorySeparator(folder));
                }
            }
        }
    }
}
