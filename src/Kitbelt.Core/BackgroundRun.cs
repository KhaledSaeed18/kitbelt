namespace Kitbelt.Core;

/// <summary>A background tool that is on right now, and when it stops.</summary>
/// <param name="started">All times are UTC, so a change of the clock for summer doesn't matter.</param>
public sealed class BackgroundRun(BackgroundEnd end, DateTime started)
{
    /// <summary>How long something has to be gone. A server that restarts is back sooner.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private DateTime? _goneSince;

    public BackgroundEnd End { get; } = end;

    /// <param name="isThere">Whether the thing it waits for is still there.</param>
    public bool IsOver(DateTime now, bool isThere)
    {
        _goneSince = isThere ? null : _goneSince ?? now;

        return Left(now) <= TimeSpan.Zero || now - _goneSince >= Patience;
    }

    /// <summary>When it stops, in a few words.</summary>
    public string Describe(DateTime now) =>
        End.While is { } thing ? thing.While
        : Left(now) is { } left ? Describe(left)
        : "Until you turn it off";

    /// <summary>Why it stopped by itself.</summary>
    public string DescribeEnd() => End.While?.Gone ?? "The time is up.";

    private TimeSpan? Left(DateTime now) => started + End.After - now;

    private static string Describe(TimeSpan left)
    {
        // Rounded up, so it starts with the time that was chosen.
        var minutes = (int)Math.Ceiling(left.TotalMinutes);

        return minutes <= 1 ? "Less than a minute left" : $"{TimeText.Of(minutes)} left";
    }
}
