using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Ports;

/// <summary>Shows what runs, in which project and on which port, and ends it.</summary>
public static class PortsTool
{
    private const string Order = "order";
    private const string Udp = "udp";

    public static ListTool Tool { get; } = new()
    {
        Id = "ports",
        Name = "Ports and processes",
        Description = "See what runs on which port, and end it",
        Group = ToolGroups.Projects,
        Icon = "\uE839",
        OtherWords =
        [
            "kill port", "localhost", "task manager", "end process", "port in use", "pid", "netstat", "3000",
        ],
        SearchHint = "Search by port, name, project or process number",
        Options =
        [
            new(Order, "Order", "Ports first, then by name", "Most memory first"),
            new(Udp, "UDP ports", "Hide", "Show"),
        ],
        Read = options => List(Snapshot.Take(), options, Environment.ProcessId),
        NothingFound = NothingFound,
    };

    private static string NothingFound(string typed)
    {
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var number = words switch
        {
            [var only] => only,
            [var name, var second] when name.Equals("port", StringComparison.OrdinalIgnoreCase) => second,
            _ => "",
        };

        return ushort.TryParse(TypedPort.Short(number), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0
            ? $"No program waits for connections on port {port}."
            : $"Nothing found for \"{typed}\".";
    }

    /// <param name="self">The number of Kitbelt's own process, which can't be ended here.</param>
    internal static IReadOnlyList<ListSection> List(
        Snapshot snapshot, IReadOnlyDictionary<string, string> options, int self)
    {
        var withUdp = options[Udp] == "Show";
        var byMemory = options[Order] == "Most memory first";
        var others = snapshot.Processes
            .Where(process => process.Project is null)
            .ToLookup(process => process.IsProtected);

        ListSection[] sections =
        [
            .. snapshot.Projects
                .OrderByDescending(running => !byMemory && running.Processes.Any(HasPorts))
                .ThenByDescending(running => byMemory ? running.Memory : 0)
                .Select(running => new ListSection(
                    running.Project.Folder, running.Project.Name, Rows(running.Processes))
                {
                    Note = running.Project.Folder,
                }),
            new("other", "Other programs", Rows(others[false])),
            new("protected", "Out of reach", Rows(others[true]))
            {
                Note = "They belong to Windows or run as administrator, so Kitbelt can't end them",
            },
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];

        bool HasPorts(RunningProcess process) => PortsOf(process, withUdp).Count > 0;

        IReadOnlyList<ListRow> Rows(IEnumerable<RunningProcess> processes)
        {
            var found = processes.Select(process => (Process: process, Ports: PortsOf(process, withUdp)));
            var ordered = byMemory
                ? found.OrderByDescending(entry => Megabytes(entry.Process))
                : found.OrderBy(entry => entry.Ports.Count == 0);

            return
            [
                .. ordered
                    .ThenBy(entry => entry.Process.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(entry => entry.Process.Started)
                    .ThenBy(entry => entry.Process.Id)
                    .Select(entry => Row(entry.Process, entry.Ports, entry.Process.Id == self)),
            ];
        }
    }

    private static IReadOnlyList<OpenPort> PortsOf(RunningProcess process, bool withUdp) =>
        Distinct(process.Ports, withUdp);

    internal static IReadOnlyList<OpenPort> Distinct(IEnumerable<OpenPort> ports, bool withUdp) =>
    [
        .. ports
            .Where(port => withUdp || port.Protocol == PortProtocol.Tcp)
            // A server usually waits on IPv4 and IPv6, which is one port for everyone else.
            .DistinctBy(port => (port.Protocol, port.Number))
            .OrderBy(port => port.Protocol)
            .ThenBy(port => port.Number),
    ];

    private static ListRow Row(RunningProcess process, IReadOnlyList<OpenPort> ports, bool isSelf) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{process.Id} {process.Started.Ticks}"), process.Name)
        {
            Mark = Describe(ports),
            Detail = process.Command is { } command ? CommandText.Short(command) : null,
            Value = $"{Megabytes(process):N0} MB",
            Numbers = [.. ports.Select(port => port.Number)],
            ExactNumber = process.Id,
            Main = process.IsProtected || isSelf ? null : End(process),
            More = [.. More(process, ports)],
        };

    internal static string? Describe(IReadOnlyList<OpenPort> ports)
    {
        var tcp = ports.Where(port => port.Protocol == PortProtocol.Tcp).Select(port => port.Number).ToArray();
        var udp = ports.Where(port => port.Protocol == PortProtocol.Udp).Select(port => port.Number).ToArray();

        string?[] parts =
        [
            tcp.Length == 0 ? null : (tcp.Length == 1 ? "Port " : "Ports ") + string.Join(", ", tcp),
            udp.Length == 0 ? null : "UDP " + string.Join(", ", udp),
        ];

        return ports.Count == 0 ? null : string.Join("   ", parts.Where(part => part is not null));
    }

    private static IEnumerable<RowAction> More(RunningProcess process, IReadOnlyList<OpenPort> ports)
    {
        if (!process.IsProtected)
        {
            foreach (var address in Addresses(ports))
            {
                yield return address;
            }
        }

        if (process.Folder is { } folder)
        {
            yield return OpenAction.ForFolder("Open its folder", folder);
        }

        if (process.Command is { } command)
        {
            yield return new CopyAction("Copy its command", command);
        }

        var number = process.Id.ToString(CultureInfo.InvariantCulture);
        yield return new CopyAction($"Copy process number {number}", number);
    }

    /// <summary>Opens what answers on the first few ports in the browser.</summary>
    internal static IEnumerable<OpenAction> Addresses(IEnumerable<OpenPort> ports)
    {
        const int maxAddresses = 3;

        return ports
            .Where(port => port.Protocol == PortProtocol.Tcp)
            .Take(maxAddresses)
            .Select(port => new OpenAction($"Open localhost:{port.Number}", $"http://localhost:{port.Number}"));
    }

    internal static DoAction End(RunningProcess process) =>
        new("End", () => Describe(process, ProcessEnder.Close(process)))
        {
            Question = new($"End {process.Name}?", "What it hasn't saved may be lost."),
        };

    private static ActionResult Describe(RunningProcess process, EndResult result) => result switch
    {
        EndResult.Ended => new($"{process.Name} has ended.", Worked: true),
        EndResult.AlreadyGone => new($"{process.Name} had already ended.", Worked: true),
        EndResult.Denied => new($"Windows doesn't let Kitbelt end {process.Name}.", Worked: false),
        _ => new($"{process.Name} is still running. It may be asking you something.", Worked: false)
        {
            Next = new("End it anyway", () => Describe(process, ProcessEnder.Stop(process))),
        },
    };

    private static long Megabytes(RunningProcess process) => Megabytes(process.Memory);

    internal static long Megabytes(long bytes) => (bytes + (1 << 19)) >> 20;
}
