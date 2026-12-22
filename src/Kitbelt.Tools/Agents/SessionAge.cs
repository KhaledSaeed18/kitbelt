namespace Kitbelt.Tools.Agents;

/// <summary>For agents that don't say when a session is closed or was cut off.</summary>
internal static class SessionAge
{
    private static readonly TimeSpan ShownFor = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan SilentFor = TimeSpan.FromMinutes(15);

    // A terminal that was forgotten for days is no news.
    private static readonly TimeSpan RunningShownFor = TimeSpan.FromDays(1);

    /// <param name="last">When something last happened in it.</param>
    /// <param name="isRunning">Whether the agent runs in the folder of the session.</param>
    public static bool IsShown(DateTime last, DateTime now, bool isRunning) =>
        now - last < (isRunning ? RunningShownFor : ShownFor);

    /// <summary>One that started to work and then says nothing for long has crashed, unless its program is there.</summary>
    public static bool MayStillWork(DateTime last, DateTime now, bool isRunning) => isRunning || now - last < SilentFor;
}
