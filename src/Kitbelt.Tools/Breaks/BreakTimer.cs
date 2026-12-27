using Kitbelt.Core;

namespace Kitbelt.Tools.Breaks;

/// <summary>Counts how long somebody has worked without a break.</summary>
/// <param name="now">In UTC, so a change of the clock for summer doesn't matter.</param>
internal sealed class BreakTimer(TimeSpan every, DateTime now)
{
    /// <summary>Whoever touches neither keys nor mouse for this long is having a break.</summary>
    public static readonly TimeSpan Away = TimeSpan.FromMinutes(5);

    // For the eyes, the rule of 20 minutes and 20 seconds is what doctors tell people.
    private static readonly TimeSpan ForEyes = TimeSpan.FromMinutes(20);

    private static readonly string[] Ideas =
    [
        "Stand up and stretch for a minute.",
        "Get a glass of water.",
        "Look out of a window for a while.",
        "Walk a few steps, and let your shoulders drop.",
    ];

    // Asked from one thread and shown by another.
    private readonly Lock _lock = new();
    private DateTime _since = now;
    private int _told;

    /// <param name="idle">Since the last key or movement of the mouse.</param>
    /// <param name="isBusy">Whether something fills the screen now, such as a presentation. The reminder waits then.</param>
    public Alert? Ask(DateTime now, TimeSpan idle, bool isBusy)
    {
        lock (_lock)
        {
            if (idle >= Away)
            {
                _since = now;
                return null;
            }

            if (now - _since < every || isBusy)
            {
                return null;
            }

            _since = now;
            return new("Time for a break", every <= ForEyes
                ? "Look at something far away for 20 seconds."
                : Ideas[_told++ % Ideas.Length]);
        }
    }

    public string Describe(DateTime now)
    {
        lock (_lock)
        {
            var minutes = (int)Math.Ceiling((_since + every - now).TotalMinutes);
            return minutes <= 1 ? "The next one comes soon" : $"The next one comes in {TimeText.Of(minutes)}";
        }
    }
}
