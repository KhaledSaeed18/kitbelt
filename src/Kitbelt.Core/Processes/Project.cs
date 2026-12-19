namespace Kitbelt.Core.Processes;

/// <summary>A folder with a Git repository in it.</summary>
public sealed record Project(string Folder)
{
    public string Name => Path.GetFileName(Folder);
}
