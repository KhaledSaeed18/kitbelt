namespace Kitbelt.Cli;

/// <summary>Where a command gets its input, and where it writes to.</summary>
/// <param name="Pipe">What is piped in, or null when the user would have to type it.</param>
/// <param name="Output">For results only, so another program can use them.</param>
/// <param name="Notes">For mistakes, and for what the app shows below a result.</param>
internal sealed record Terminal(Stream? Pipe, TextWriter Output, TextWriter Notes)
{
    /// <summary>Whether someone sees the notes at once.</summary>
    public bool ShowsNotes { get; init; }

    /// <summary>How many letters fit in a line, or null when the result doesn't go to a window.</summary>
    public int? Width { get; init; }
}
