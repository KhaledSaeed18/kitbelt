namespace Kitbelt.Tools.Agents;

internal enum AgentState
{
    NeedsYou,
    Working,
    Idle,
}

/// <summary>A session of an agent that is open now, or was used a moment ago.</summary>
/// <param name="Id">Stays the same as long as the session exists.</param>
/// <param name="Since">When its state began, in UTC.</param>
internal sealed record AgentSession(string Id, string Agent, AgentState State, string Title, string? Folder, DateTime Since)
{
    /// <summary>What it waits for, in the words of the agent.</summary>
    public string? Reason { get; init; }

    /// <summary>The number of its process, when that is known.</summary>
    public int? Process { get; init; }
}

internal static class AgentSessions
{
    /// <summary>The same session can be open twice. The one that needs the user most counts.</summary>
    public static IEnumerable<AgentSession> Once(this IEnumerable<AgentSession> sessions) =>
        sessions.OrderBy(session => session.State).DistinctBy(session => session.Id);
}
