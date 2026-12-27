namespace Kitbelt.Core.Processes;

/// <summary>A process, with its ports and the project it works in.</summary>
public sealed record RunningProcess(int Id, string Name, DateTime Started)
{
    /// <summary>The number of the process that started it, which may have ended since.</summary>
    public int Parent { get; init; }

    /// <summary>The memory only this process uses, in bytes.</summary>
    public long Memory { get; init; }

    /// <summary>
    /// Windows keeps it out of reach, because it runs as administrator or as another user. Its folder
    /// and its command are unknown then.
    /// </summary>
    public bool IsProtected { get; init; }

    /// <summary>The folder it works in.</summary>
    public string? Folder { get; init; }

    /// <summary>The command that started it. It can contain secrets, so never write it to a file.</summary>
    public string? Command { get; init; }

    public Project? Project { get; init; }

    public IReadOnlyList<OpenPort> Ports { get; init; } = [];
}
