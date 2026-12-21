using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>
/// Keeps this command out of the lists. It ends right after, and what was searched for is in its own command
/// line, so a free port would look as if something used it.
/// </summary>
internal static class OwnProcess
{
    public static Tool LeaveOutOf(Tool tool) =>
        tool is ListTool list
            ? list with
            {
                Read = options =>
                {
                    // In the folder of a project, it would count as running there.
                    Environment.CurrentDirectory = Environment.SystemDirectory;
                    return Without(list.Read(options), Environment.ProcessId);
                },
            }
            : tool;

    internal static IReadOnlyList<ListSection> Without(IReadOnlyList<ListSection> sections, int process) =>
    [
        .. sections
            .Select(section => section with { Rows = [.. section.Rows.Where(row => row.ExactNumber != process)] })
            .Where(section => section.Rows.Count > 0),
    ];
}
