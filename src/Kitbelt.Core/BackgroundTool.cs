namespace Kitbelt.Core;

/// <summary>
/// A tool that keeps working until it is turned off, also while the window is closed. All of them share
/// one page, so a new one only has to say what it does and when it can stop.
/// </summary>
public sealed record BackgroundTool : Tool
{
    /// <summary>
    /// Turns it on, until the result is disposed. It gets the choice for every option of the tool, by
    /// option id, and is called on the thread of the window. An <see cref="IReminder"/> can also tell things.
    /// </summary>
    public required Func<IReadOnlyDictionary<string, string>, IDisposable> Start { get; init; }

    /// <summary>What to say while it is on.</summary>
    public required string On { get; init; }

    /// <summary>What to say while it is off.</summary>
    public required string Off { get; init; }

    /// <summary>What else there is to know, in one sentence.</summary>
    public required string Hint { get; init; }

    /// <summary>The ways to turn it on. Each one is a button.</summary>
    public required IReadOnlyList<BackgroundEnd> Ends { get; init; }

    /// <summary>
    /// Whether opening the tool turns it on in the first way. Opened again from another app, it goes off.
    /// </summary>
    public bool StartsWhenOpened { get; init; }

    /// <summary>Whether it is on again in the first way when Kitbelt starts, if it was on before.</summary>
    public bool ReturnsAfterStart { get; init; }

    /// <summary>More ways, for tools with too many to show.</summary>
    public BackgroundSearch? Search { get; init; }

    /// <summary>What it keeps, for tools where the user places or lists something.</summary>
    public BackgroundText? Text { get; init; }

    /// <summary>The image it needs. Without one, it can't be turned on.</summary>
    public BackgroundPicture? Picture { get; init; }
}

/// <param name="Name">The heading above the box.</param>
/// <param name="Hint">What to type, shown while nothing is typed.</param>
/// <param name="Find">What fits the typed text, best first. Never called on the thread of the window.</param>
/// <param name="NothingFound">What to say when nothing fits.</param>
public sealed record BackgroundSearch(
    string Name, string Hint, Func<string, IReadOnlyList<BackgroundEnd>> Find, Func<string, string> NothingFound);

/// <summary>When a tool stops by itself. Without a time or a check, only the user stops it.</summary>
public sealed record BackgroundEnd(string Name)
{
    /// <summary>A short line next to the name.</summary>
    public string? Detail { get; init; }

    /// <summary>Stops after this time.</summary>
    public TimeSpan? After { get; init; }

    /// <summary>Stops when this is gone.</summary>
    public WatchedThing? While { get; init; }

    /// <summary>What a screen reader says for it in a list.</summary>
    public override string ToString() => Detail is null ? Name : $"{Name}, {Detail}";
}

/// <param name="While">What to say meanwhile, such as "While port 3000 is in use".</param>
/// <param name="Gone">What to say afterwards, such as "Port 3000 is free again."</param>
/// <param name="IsThere">Called every few seconds, and never on the thread of the window.</param>
public sealed record WatchedThing(string While, string Gone, Func<bool> IsThere);
