using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.KeepAwake;

/// <summary>Finds the ports and programs that Keep awake can wait for.</summary>
internal static class RunningThings
{
    private const int MaxResults = 7;

    /// <param name="self">The number of Kitbelt's own process, which is always there.</param>
    public static IReadOnlyList<BackgroundEnd> Find(Snapshot snapshot, string typed, int self)
    {
        string[] words =
            [.. typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(TypedPort.Short)];
        if (words.Length == 0)
        {
            return [];
        }

        var processes = snapshot.Processes.Where(process => process.Id != self).ToArray();
        var found = Ports(processes).Concat(Programs(processes))
            .Where(end => words.All(word => Contains(end.Name, word) || Contains(end.Detail, word)));

        // Who types a number means a port, and everyone else a program.
        var wantsPort = words.Any(word => char.IsAsciiDigit(word[0]));

        return
        [
            .. found
                .OrderBy(end => end.Name.StartsWith("Port ", StringComparison.Ordinal) != wantsPort)
                .ThenBy(end => !end.Name.Split(' ')[^1].StartsWith(words[^1], StringComparison.CurrentCultureIgnoreCase))
                .Take(MaxResults),
        ];
    }

    private static IEnumerable<BackgroundEnd> Ports(IReadOnlyList<RunningProcess> processes) =>
        processes
            .SelectMany(process => process.Ports, (process, port) => (process, port))
            .Where(open => open.port.Protocol == PortProtocol.Tcp)
            .DistinctBy(open => open.port.Number)
            .OrderBy(open => open.port.Number)
            .Select(open =>
            {
                var number = open.port.Number;
                var name = string.Create(CultureInfo.InvariantCulture, $"Port {number}");

                return new BackgroundEnd(name)
                {
                    Detail = NameOf(open.process),
                    While = new(
                        $"While port {number} is in use",
                        $"{name} is free again.",
                        () => PortTable.Read()
                            .Any(port => port.Protocol == PortProtocol.Tcp && port.Number == number)),
                };
            });

    /// <summary>
    /// All processes of a program in one project count as one thing, so it doesn't matter when one of
    /// them is replaced by the next.
    /// </summary>
    private static IEnumerable<BackgroundEnd> Programs(IReadOnlyList<RunningProcess> processes) =>
        processes
            .GroupBy(KeyOf)
            .OrderBy(program => program.First().Project is null)
            .ThenBy(program => program.First().Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(program => program.First().Project?.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(program =>
            {
                var first = program.First();

                return new BackgroundEnd(first.Name)
                {
                    Detail = first.Project is { } project ? $"in {project.Name}" : null,
                    While = new(
                        $"While {NameOf(first)} is running",
                        $"{NameOf(first)} has ended.",
                        () => Snapshot.Take().Processes.Any(process => KeyOf(process) == program.Key)),
                };
            });

    private static string NameOf(RunningProcess process) =>
        process.Project is { } project ? $"{process.Name} in {project.Name}" : process.Name;

    private static (string Name, string? Folder) KeyOf(RunningProcess process) =>
        (process.Name.ToUpperInvariant(), process.Project?.Folder.ToUpperInvariant());

    private static bool Contains(string? text, string word) =>
        text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) ?? false;
}
