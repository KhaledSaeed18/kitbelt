namespace Kitbelt.Core.Processes;

/// <summary>Finds an installed program by its name.</summary>
public static class ProgramFile
{
    /// <summary>
    /// Looks only where the PATH says. Windows itself would look in the current folder first, and that can be one
    /// from somebody else.
    /// </summary>
    /// <param name="name">With its ending, such as git.exe.</param>
    public static string? Find(string name) => Find(name, Environment.GetEnvironmentVariable("PATH") ?? "");

    internal static string? Find(string name, string path) =>
        path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);
}
