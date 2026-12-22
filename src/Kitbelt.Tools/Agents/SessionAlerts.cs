using Kitbelt.Core;

namespace Kitbelt.Tools.Agents;

/// <summary>Tells when a session starts to wait for the user, and if wanted, when it is done.</summary>
internal sealed class SessionAlerts(bool alsoDone)
{
    // Who gets an answer this fast is still looking at it.
    private static readonly TimeSpan ShortWork = TimeSpan.FromSeconds(30);

    // A session that is gone stays in here, because its file can't be read for a moment now and then.
    private readonly Dictionary<string, (AgentState State, DateTime WorksSince)> _before = [];

    /// <returns>What is new since the last time, or null.</returns>
    public Alert? Next(IReadOnlyList<AgentSession> sessions, DateTime now)
    {
        var news = new List<(AgentSession Session, string What)>();

        foreach (var session in sessions.Once())
        {
            var isKnown = _before.TryGetValue(session.Id, out var before);

            if (session.State == AgentState.NeedsYou && !(isKnown && before.State == AgentState.NeedsYou))
            {
                news.Add((session, "needs you"));
            }
            else if (alsoDone
                && session.State == AgentState.Idle
                && isKnown
                && before.State == AgentState.Working
                && now - before.WorksSince >= ShortWork)
            {
                news.Add((session, "is done"));
            }

            _before[session.Id] = (session.State, isKnown && before.State == AgentState.Working ? before.WorksSince : now);
        }

        return news switch
        {
            [] => null,
            [var (session, what)] => new Alert($"{Shorten(session.Title, 45)} {what}", SessionsTool.Describe(session)),
            _ => new Alert($"{news.Count} sessions", string.Join('\n', news.Select(one => $"{Shorten(one.Session.Title, 45)} {one.What}"))),
        };
    }

    /// <summary>Windows cuts off a long title at its end, where the news is.</summary>
    private static string Shorten(string title, int maxLength) =>
        title.Length <= maxLength ? title : string.Concat(title.AsSpan(0, maxLength).TrimEnd(), "…");
}
