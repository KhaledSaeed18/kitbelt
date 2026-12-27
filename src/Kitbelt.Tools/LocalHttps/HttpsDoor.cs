using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Kitbelt.Tools.LocalHttps;

/// <summary>Where a name leads.</summary>
internal sealed record DoorSite(int Port, X509Certificate2 Certificate);

/// <summary>
/// Takes https:// connections of this PC, and hands what is inside to the server of the name, byte for byte. So
/// WebSockets and streams work too. It listens on this PC only.
/// </summary>
internal sealed class HttpsDoor : IDisposable
{
    private static readonly TimeSpan HandshakeLimit = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource _stop = new();
    private readonly List<TcpListener> _listeners = [];

    /// <exception cref="SocketException">Another program has the port.</exception>
    public HttpsDoor(int port = 443)
    {
        try
        {
            Listen(IPAddress.Loopback, port);
            Port = ((IPEndPoint)_listeners[0].LocalEndpoint).Port;
            // Browsers try this one first for .localhost.
            Listen(IPAddress.IPv6Loopback, Port);
        }
        catch (SocketException) when (_listeners.Count > 0 && !Socket.OSSupportsIPv6)
        {
            // Then nobody asks there.
        }
        catch (SocketException)
        {
            Dispose();
            throw;
        }

        _listeners.ForEach(listener => _ = AcceptAsync(listener));
    }

    public int Port { get; }

    /// <summary>The names that are on.</summary>
    public IReadOnlyDictionary<string, DoorSite> Sites { get; set; } = new Dictionary<string, DoorSite>();

    public void Dispose()
    {
        _stop.Cancel();
        _listeners.ForEach(listener => listener.Dispose());
    }

    private void Listen(IPAddress address, int port)
    {
        var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
        listener.Start();
        _listeners.Add(listener);
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                _ = ServeAsync(await listener.AcceptTcpClientAsync(_stop.Token));
            }
            catch (Exception problem) when (problem is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                // One visitor less, or the end.
            }
        }
    }

    private async Task ServeAsync(TcpClient visitor)
    {
        try
        {
            using (visitor)
            {
                visitor.NoDelay = true;
                await using var secure = new SslStream(visitor.GetStream());
                DoorSite? site = null;

                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
                {
                    limit.CancelAfter(HandshakeLimit);
                    await secure.AuthenticateAsServerAsync(
                        (_, hello, _, _) => ValueTask.FromResult(new SslServerAuthenticationOptions
                        {
                            // Without a name that is on, the connection fails, as if nothing was here.
                            ServerCertificate = (site = Sites.GetValueOrDefault(hello.ServerName.ToLowerInvariant()))?.Certificate
                                ?? throw new AuthenticationException("There is no such site."),
                            ApplicationProtocols = [SslApplicationProtocol.Http11],
                        }),
                        null,
                        limit.Token);
                }

                using var server = await ConnectAsync(site!.Port, _stop.Token);

                if (server is null)
                {
                    await RefuseAsync(secure, site.Port, _stop.Token);
                    return;
                }

                await using var inside = server.GetStream();
                using var ending = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                var there = CopyAsync(secure, inside, () => server.Client.Shutdown(SocketShutdown.Send), ending.Token);
                var back = CopyAsync(inside, secure, () => { }, ending.Token);

                // When the server is done, there is nothing to wait for. When only the visitor is, its answer still comes.
                await back;
                await ending.CancelAsync();
                await there;
            }
        }
        catch (Exception problem) when (problem is IOException or SocketException or AuthenticationException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // Browsers open and drop connections all the time.
        }
    }

    /// <summary>Some servers only listen on one of the two addresses of this PC.</summary>
    private static async Task<TcpClient?> ConnectAsync(int port, CancellationToken stop)
    {
        foreach (var address in (IPAddress[])[IPAddress.Loopback, IPAddress.IPv6Loopback])
        {
            var client = new TcpClient(address.AddressFamily) { NoDelay = true };

            try
            {
                await client.ConnectAsync(address, port, stop);
                return client;
            }
            catch (SocketException)
            {
                client.Dispose();
            }
        }

        return null;
    }

    private static async Task CopyAsync(Stream from, Stream to, Action done, CancellationToken stop)
    {
        try
        {
            await from.CopyToAsync(to, stop);
            done();
        }
        catch (Exception problem) when (problem is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            // One side is gone, so the other one ends too.
        }
    }

    private static async Task RefuseAsync(SslStream visitor, int port, CancellationToken stop)
    {
        // Read the request first, or the browser would see a broken connection.
        _ = await visitor.ReadAsync(new byte[16 * 1024], stop);
        var text = $"Nothing answers on port {port} of this PC. Start the server of the project, and load this page again.";
        await visitor.WriteAsync(
            Encoding.ASCII.GetBytes($"HTTP/1.1 502 Bad Gateway\r\nContent-Type: text/plain\r\nContent-Length: {text.Length}\r\nConnection: close\r\n\r\n{text}"), stop);
    }
}
