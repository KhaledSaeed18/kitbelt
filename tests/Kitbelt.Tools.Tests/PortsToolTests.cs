using System.Net;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Tests;

public class PortsToolTests
{
    private const int Self = 9;

    private static readonly Snapshot Sample = new(
    [
        Running(1, "conhost", @"C:\code\shop"),
        Running(5, "git", @"C:\code\blog", memory: 200),
        Running(2, "node", @"C:\code\shop", memory: 80, Tcp(3000, "0.0.0.0"), Tcp(3000, "::"), UdpPort(5353)),
        Running(3, "Code", null, memory: 300),
        Running(Self, "Kitbelt", null, memory: 50),
        Running(4, "System", null, memory: 1, Tcp(445, "::")) with { IsProtected = true, Command = null },
    ]);

    [Fact]
    public void Shows_projects_with_ports_first_and_what_is_out_of_reach_last() =>
        Assert.Equal(
            ["shop: node, conhost", "blog: git", "Other programs: Code, Kitbelt", "Out of reach: System"],
            List().Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => row.Name))}"));

    [Fact]
    public void Can_show_the_most_memory_first() =>
        Assert.Equal(
            ["git", "node", "conhost", "Code", "Kitbelt", "System"],
            List(order: "Most memory first").SelectMany(section => section.Rows).Select(row => row.Name));

    [Fact]
    public void Names_a_port_once_for_both_kinds_of_address()
    {
        var node = Row("node");

        Assert.Equal("Port 3000", node.Mark);
        Assert.Equal([3000], node.Numbers);
        Assert.Equal("80 MB", node.Value);
        Assert.Null(Row("conhost").Mark);
    }

    [Fact]
    public void Shows_udp_ports_when_asked() =>
        Assert.Equal("Port 3000   UDP 5353", List(udp: "Show")[0].Rows[0].Mark);

    [Fact]
    public void Offers_to_end_only_what_it_can()
    {
        Assert.NotNull(Assert.IsType<DoAction>(Row("node").Main).Question);
        Assert.Null(Row("System").Main);
        Assert.Null(Row("Kitbelt").Main);
    }

    [Fact]
    public void Offers_what_fits_a_process()
    {
        Assert.Equal(
            ["Open localhost:3000", "Open its folder", "Copy its command", "Copy process number 2"],
            Row("node").More.Select(action => action.Name));
        Assert.Equal(["Copy process number 4"], Row("System").More.Select(action => action.Name));
    }

    [Theory]
    [InlineData("3001", "No program waits for connections on port 3001.")]
    [InlineData("70000", "Nothing found for \"70000\".")]
    [InlineData("nodd", "Nothing found for \"nodd\".")]
    public void Says_when_a_port_is_free(string typed, string expected) =>
        Assert.Equal(expected, PortsTool.Tool.NothingFound(typed));

    [Fact]
    public void Reads_this_pc()
    {
        var sections = PortsTool.Tool.Read(new ToolOptions().Of(PortsTool.Tool));

        Assert.Contains(sections, section => section.Id == "protected");
        Assert.Distinct(sections.SelectMany(section => section.Rows).Select(row => row.Id));
    }

    private static IReadOnlyList<ListSection> List(string order = "Ports first, then by name", string udp = "Hide") =>
        PortsTool.List(Sample, new Dictionary<string, string> { ["order"] = order, ["udp"] = udp }, Self);

    private static ListRow Row(string name) =>
        List().SelectMany(section => section.Rows).Single(row => row.Name == name);

    private static RunningProcess Running(
        int id, string name, string? project, long memory = 1, params OpenPort[] ports) =>
        new(id, name, DateTime.UnixEpoch)
        {
            Memory = memory << 20,
            Command = name + " start",
            Folder = project,
            Project = project is null ? null : new Project(project),
            Ports = ports,
        };

    private static OpenPort Tcp(int number, string address) =>
        new(number, PortProtocol.Tcp, IPAddress.Parse(address), 2);

    private static OpenPort UdpPort(int number) => new(number, PortProtocol.Udp, IPAddress.Any, 2);
}
