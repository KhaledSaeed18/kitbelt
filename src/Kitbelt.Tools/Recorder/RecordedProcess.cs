namespace Kitbelt.Tools.Recorder;

/// <summary>A process that a recorded command started, itself or through others.</summary>
/// <param name="Name">Null when it was over before anybody could look.</param>
/// <param name="Command">What started it. It can hold secrets, so it is never written to a file.</param>
internal sealed record RecordedProcess(int Id, string? Name, string? Command, int Parent, DateTime Started)
{
    /// <summary>Null while it runs.</summary>
    public DateTime? Ended { get; init; }

    /// <summary>How long it kept the processor busy, on all cores together.</summary>
    public TimeSpan Busy { get; init; }

    public int Code { get; init; }
}

/// <summary>What is known about a recording at one moment. The times are in UTC.</summary>
/// <param name="Id">Another one for each recording.</param>
/// <param name="Ended">When the command itself was done. Others that it started may go on.</param>
/// <param name="Code">The number it ended with.</param>
/// <param name="Processes">All that it started, without the window and the command line around it.</param>
internal sealed record Recorded(
    int Id, string Command, string Folder, DateTime Started, DateTime? Ended, int Code, IReadOnlyList<RecordedProcess> Processes);
