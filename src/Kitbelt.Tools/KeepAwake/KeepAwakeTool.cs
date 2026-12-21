using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.KeepAwake;

/// <summary>Keeps the PC awake for a time, or while something runs.</summary>
public static class KeepAwakeTool
{
    private const string Screen = "screen";
    private const string ScreenStaysOn = "Stays on";

    public static BackgroundTool Tool { get; } = new()
    {
        Id = "keep-awake",
        Name = "Keep awake",
        Description = "Stay awake while something is running",
        Group = ToolGroups.Projects,
        Icon = "\uEC32",
        OtherWords = ["caffeine", "prevent sleep", "insomnia", "awake", "no sleep"],
        Options = [new(Screen, "Screen", ScreenStaysOn, "Can turn off")],
        On = "This PC stays awake",
        Off = "This PC goes to sleep as usual",
        Hint = "It ends when you quit Kitbelt. Closing the lid or choosing Sleep still works.",
        Ends =
        [
            new("Until I turn it off"),
            new("30 minutes") { After = TimeSpan.FromMinutes(30) },
            new("1 hour") { After = TimeSpan.FromHours(1) },
            new("2 hours") { After = TimeSpan.FromHours(2) },
            new("4 hours") { After = TimeSpan.FromHours(4) },
        ],
        Search = new(
            "For another time, or while something is running",
            "Type 45 min, a port or the name of a program",
            typed => TypedTime.Read(typed) is { } time
                ? [time]
                : RunningThings.Find(Snapshot.Take(), typed, Environment.ProcessId),
            typed => $"Nothing that runs now fits \"{typed}\"."),
        Start = options => new PowerRequest("Keep awake is on in Kitbelt", options[Screen] == ScreenStaysOn),
    };
}
