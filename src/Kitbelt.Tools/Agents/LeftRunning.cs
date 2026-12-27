using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Agents;

/// <summary>A program that came from a command of an agent.</summary>
internal sealed record LeftProgram(RunningProcess Process, AgentRun Run, AgentCommand Command);

/// <summary>
/// Finds the programs that the commands of agents left running. Windows doesn't keep who started what, so three
/// things have to fit: a program began while a command ran, it works in the folder of the session, and it doesn't
/// belong to a terminal or an app of the user.
/// </summary>
internal static class LeftRunning
{
    private static readonly string[] Agents = ["claude", "codex", "opencode"];

    // What Windows starts for every window with text.
    private static readonly string[] Windows = ["conhost", "OpenConsole"];

    // The log and Windows don't look at the clock in the same moment. A longer time would take what the next command starts.
    private static readonly TimeSpan Before = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan After = TimeSpan.FromSeconds(0.2);

    public static IReadOnlyList<LeftProgram> Find(IReadOnlyList<AgentRun> runs, IReadOnlyList<RunningProcess> processes)
    {
        var byId = processes.ToDictionary(process => process.Id);
        var found = new Dictionary<int, LeftProgram>();

        // Parents come first, because they are older.
        foreach (var process in processes.Where(process => !process.IsProtected && !Is(process, Agents)).OrderBy(process => process.Started))
        {
            var parent = ParentOf(process);

            if (parent is not null && found.TryGetValue(parent.Id, out var above))
            {
                found[process.Id] = above with { Process = process };
                continue;
            }

            var agent = parent;

            while (agent is not null && !Is(agent, Agents))
            {
                agent = ParentOf(agent);
            }

            // Whatever started it still runs, and isn't an agent. So it is the user's.
            if (parent is not null && agent is null)
            {
                continue;
            }

            foreach (var run in runs)
            {
                if ((IsIn(process.Folder, run.Folder) || IsIn(agent?.Folder, run.Folder)) && CommandAt(run, process.Started) is { } command)
                {
                    found[process.Id] = new(process, run, command);
                    break;
                }
            }
        }

        return [.. found.Values.Where(left => !Is(left.Process, Windows))];

        // A parent is always older. A younger process only has the number of one that ended.
        RunningProcess? ParentOf(RunningProcess process) =>
            byId.GetValueOrDefault(process.Parent) is { } parent && parent.Id != process.Id && parent.Started <= process.Started ? parent : null;
    }

    private static AgentCommand? CommandAt(AgentRun run, DateTime started) =>
        run.Commands.LastOrDefault(command => started >= command.Started - Before && (command.Ended is not { } ended || started <= ended + After));

    private static bool Is(RunningProcess process, string[] names) => names.Contains(process.Name, StringComparer.OrdinalIgnoreCase);

    private static bool IsIn(string? folder, string? above) =>
        folder is not null
        && above is not null
        && (folder.Equals(above, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(above + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
}
