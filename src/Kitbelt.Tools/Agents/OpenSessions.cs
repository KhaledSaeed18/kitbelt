using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>
/// Matches the sessions of an agent with its programs, by their folder. Only as many sessions are open in a
/// folder as programs run there, so the ones used last have to be asked about first.
/// </summary>
internal sealed class OpenSessions(Programs programs, string agent)
{
    private readonly Dictionary<string, int> _asked = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>The program that is most likely the one of the session, and whether the session is open in it.</returns>
    public (RunningProgram? Program, bool IsOpen) Of(string? folder)
    {
        if (folder is null || programs.Find(agent, folder) is not { } program)
        {
            return (null, false);
        }

        var before = _asked.GetValueOrDefault(folder);
        _asked[folder] = before + 1;

        return (program, before < programs.Count(agent, folder));
    }
}
