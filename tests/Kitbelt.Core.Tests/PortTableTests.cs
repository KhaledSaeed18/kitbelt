using System.Net;
using System.Net.Sockets;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class PortTableTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::1", true)]
    [InlineData("::", false)]
    public void Finds_a_server_and_who_can_reach_it(string address, bool local)
    {
        using var server = new TcpListener(IPAddress.Parse(address), 0);
        server.Start();

        var port = Find(PortProtocol.Tcp, server.LocalEndpoint);

        Assert.Equal(IPAddress.Parse(address), port.Address);
        Assert.Equal(local, port.IsLocal);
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
