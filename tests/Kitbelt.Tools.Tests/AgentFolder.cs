using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

/// <summary>A made-up PC: a home folder and projects, in a folder that is gone after the test.</summary>
internal sealed class AgentFolder : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public string Home => Path.Combine(_root, "me");

    public AgentHomes Homes => AgentHomes.Find(Home, _ => null);

    public string PathOf(string name) => Path.GetFullPath(Path.Combine(_root, name));

    /// <summary>Writes a file, with its folders.</summary>
    public string Write(string name, string text = "text")
    {
        var path = PathOf(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public AgentPlace Place(string name, bool isStart = true) => new(Directory.CreateDirectory(PathOf(name)).FullName, null, isStart);

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
