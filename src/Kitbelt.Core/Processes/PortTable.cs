using System.Buffers.Binary;
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace Kitbelt.Core.Processes;

/// <summary>Asks Windows which ports are open, and which process holds each one.</summary>
public static class PortTable
{
    private const int IPv4 = 2;
    private const int IPv6 = 23;

    public static IReadOnlyList<OpenPort> Read() =>
    [
        .. Read(PortProtocol.Tcp, IPv4, new Row(Size: 24, Address: 4, AddressSize: 4, Port: 8, Process: 20)),
        .. Read(PortProtocol.Tcp, IPv6, new Row(Size: 56, Address: 0, AddressSize: 16, Port: 20, Process: 52)),
        .. Read(PortProtocol.Udp, IPv4, new Row(Size: 12, Address: 0, AddressSize: 4, Port: 4, Process: 8)),
        .. Read(PortProtocol.Udp, IPv6, new Row(Size: 28, Address: 0, AddressSize: 16, Port: 20, Process: 24)),
    ];

    private static List<OpenPort> Read(PortProtocol protocol, int family, Row row)
    {
        var table = ReadTable(protocol, family);
        var ports = new List<OpenPort>();

        // The number of rows comes first, then the rows.
        for (var (left, at) = (BitConverter.ToInt32(table), 4); left > 0; left--, at += row.Size)
        {
            ports.Add(new OpenPort(
                BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(at + row.Port)),
                protocol,
                new IPAddress(table.AsSpan(at + row.Address, row.AddressSize)),
                BitConverter.ToInt32(table, at + row.Process)));
        }

        return ports;
    }

    private static byte[] ReadTable(PortProtocol protocol, int family)
    {
        const int tooSmall = 122;
        const int tcpListeners = 3;
        const int udpOwners = 1;

        var table = new byte[16 * 1024];

        while (true)
        {
            var size = table.Length;
            var error = protocol == PortProtocol.Tcp
                ? GetExtendedTcpTable(table, ref size, false, family, tcpListeners, 0)
                : GetExtendedUdpTable(table, ref size, false, family, udpOwners, 0);

            if (error == 0)
            {
                return table;
            }

            if (error != tooSmall)
            {
                throw new Win32Exception(error);
            }

            // More ports can open before the next try, so leave some room.
            table = new byte[size + 4096];
        }
    }

    [DllImport("iphlpapi.dll")]
    private static extern int GetExtendedTcpTable(
        byte[] table, ref int size, bool sort, int family, int kind, int reserved);

    [DllImport("iphlpapi.dll")]
    private static extern int GetExtendedUdpTable(
        byte[] table, ref int size, bool sort, int family, int kind, int reserved);

    /// <summary>Where the values are in one row of a table, in bytes.</summary>
    private readonly record struct Row(int Size, int Address, int AddressSize, int Port, int Process);
}
