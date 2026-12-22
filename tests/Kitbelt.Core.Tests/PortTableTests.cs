using System.Net;
using System.Net.Sockets;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class PortTableTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void Finds_a_server_that_only_this_pc_can_reach(string address)
    {
        using var server = new TcpListener(IPAddress.Parse(address), 0);
        server.Start();

        var port = Find(PortProtocol.Tcp, server.LocalEndpoint);

        Assert.Equal(IPAddress.Parse(address), port.Address);
        Assert.True(port.IsLocal);
    }

    // Windows itself listens on port 135. Opening such a port here would make its firewall ask.
    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    public void Finds_a_server_that_others_can_reach(string address)
    {
        var port = Assert.Single(PortTable.Read(), port =>
            port.Protocol == PortProtocol.Tcp && port.Number == 135 && port.Address.Equals(IPAddress.Parse(address)));

        Assert.False(port.IsLocal);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void Finds_a_udp_port(string address)
    {
        using var socket = new UdpClient(new IPEndPoint(IPAddress.Parse(address), 0));

        Assert.Equal(IPAddress.Parse(address), Find(PortProtocol.Udp, socket.Client.LocalEndPoint!).Address);
    }

    [Fact]
    public void Leaves_out_a_closed_port()
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var number = ((IPEndPoint)server.LocalEndpoint).Port;
        server.Stop();

        Assert.DoesNotContain(PortTable.Read(), port =>
            port.Number == number && port.ProcessId == Environment.ProcessId && port.Protocol == PortProtocol.Tcp);
    }

    private static OpenPort Find(PortProtocol protocol, EndPoint end) =>
        Assert.Single(PortTable.Read(), port =>
            port.Protocol == protocol
            && port.Number == ((IPEndPoint)end).Port
            && port.ProcessId == Environment.ProcessId);
}
