using System.Net;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.KeepAwake;

namespace Kitbelt.Tools.Tests;

public class RunningThingsTests
{
    private const int Self = 9;

    private static readonly Snapshot Sample = new(
    [
        Running(1, "node", @"C:\code\shop", 3000, 3001),
        Running(2, "node", @"C:\code\shop"),
        Running(3, "node", @"C:\code\blog"),
        Running(4, "Code", null),
        Running(5, "postgres", null, 5432, 3000),
        Running(Self, "Kitbelt", null),
    ]);

    [Theory]
    [InlineData("node", "node in blog|node in shop|Port 3000 node in shop|Port 3001 node in shop")]
    [InlineData("node shop", "node in shop|Port 3000 node in shop|Port 3001 node in shop")]
    [InlineData("3000", "Port 3000 node in shop")]
    [InlineData("port 300", "Port 3000 node in shop|Port 3001 node in shop")]
    [InlineData("localhost:3001", "Port 3001 node in shop")]
    [InlineData("CODE", "Code")]
    [InlineData("kitbelt", "")]
    [InlineData("  ", "")]
    public void Finds_ports_and_programs(string typed, string expected) =>
        Assert.Equal(expected, string.Join('|', Find(typed).Select(end => $"{end.Name} {end.Detail}".Trim())));

    [Fact]
    public void Never_shows_more_than_fit()
    {
        var many = new Snapshot([.. Enumerable.Range(1, 30).Select(id => Running(id, $"app{id}", null))]);

        Assert.Equal(7, RunningThings.Find(many, "app", Self).Count);
    }

    [Fact]
    public void Notices_when_a_port_is_free_again()
    {
        var server = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;
        // The tests run as the process that is left out, so use another number for it.
        var waiting = RunningThings.Find(Snapshot.Take(), $"{port}", self: 0)
            .Single(end => end.Name == $"Port {port}").While!;

        Assert.True(waiting.IsThere());
        server.Stop();
        Assert.False(waiting.IsThere());
    }

    private static IReadOnlyList<BackgroundEnd> Find(string typed) => RunningThings.Find(Sample, typed, Self);

    private static RunningProcess Running(int id, string name, string? project, params int[] ports) =>
        new(id, name, DateTime.UnixEpoch)
        {
            Folder = project,
            Project = project is null ? null : new Project(project),
            Ports = [.. ports.Select(port => new OpenPort(port, PortProtocol.Tcp, IPAddress.Any, id))],
        };
}
