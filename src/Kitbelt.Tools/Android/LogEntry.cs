using System.Globalization;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Android;

/// <summary>What an app wrote into the log of Android in one go, such as an error with the place it came from.</summary>
/// <param name="Number">Counts up, so that no two have the same.</param>
/// <param name="Time">As the device wrote it, such as "14:05:09.123".</param>
/// <param name="Level">V, D, I, W, E or F.</param>
internal sealed partial record LogEntry(long Number, string Time, int Process, int Thread, char Level, string Tag, string Text)
{
    /// <summary>Whether a line belongs to the same message.</summary>
    public bool GoesOnWith(LogEntry next) =>
        (Time, Process, Thread, Level, Tag) == (next.Time, next.Process, next.Thread, next.Level, next.Tag)
        // An error is written line by line, and that can take a moment.
        || (Level is 'E' or 'F' && (Process, Thread, Level, Tag) == (next.Process, next.Thread, next.Level, next.Tag) && Follows().IsMatch(next.Text));

    /// <summary>A line of "logcat -v threadtime", or null for one that is something else.</summary>
    public static LogEntry? Read(string line, long number) => Line().Match(line) is { Success: true } found
        ? new(
            number,
            found.Groups["time"].Value,
            int.Parse(found.Groups["process"].Value, CultureInfo.InvariantCulture),
            int.Parse(found.Groups["thread"].Value, CultureInfo.InvariantCulture),
            found.Groups["level"].Value[0],
            found.Groups["tag"].Value.Trim(),
            found.Groups["text"].Value)
        : null;

    [GeneratedRegex(@"\A\d\d-\d\d (?<time>\d\d:\d\d:\d\d\.\d{3})\s+(?<process>\d+)\s+(?<thread>\d+) (?<level>[VDIWEF]) (?<tag>.*?)\s*: (?<text>.*)\z")]
    private static partial Regex Line();

    [GeneratedRegex(@"\A(\s+at |\s+\.\.\. |Caused by: |\s+Suppressed: |Process: |[\w.$]+(Exception|Error)\b)")]
    private static partial Regex Follows();
}
