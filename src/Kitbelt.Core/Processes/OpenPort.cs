using System.Net;

namespace Kitbelt.Core.Processes;

public enum PortProtocol
{
    Tcp,
    Udp,
}

/// <summary>A port that a process holds: it waits for TCP connections there, or uses it for UDP.</summary>
public sealed record OpenPort(int Number, PortProtocol Protocol, IPAddress Address, int ProcessId)
{
    /// <summary>Whether only programs on this PC can reach it.</summary>
    public bool IsLocal => IPAddress.IsLoopback(Address);
}
