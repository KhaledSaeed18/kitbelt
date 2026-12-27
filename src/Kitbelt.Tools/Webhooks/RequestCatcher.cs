using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Kitbelt.Tools.Webhooks;

/// <summary>A request that somebody sent to this PC.</summary>
/// <param name="Target">The path with the parameters.</param>
/// <param name="IsCut">Whether the body was longer than what is kept.</param>
internal sealed record CaughtRequest(
    int Id, DateTime Time, string Method, string Target, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[] Body, bool IsCut)
{
    public string? this[string header] => Headers.FirstOrDefault(one => one.Key.Equals(header, StringComparison.OrdinalIgnoreCase)).Value;
}

/// <summary>
/// A small server that keeps each request and always gives the same short answer. It listens on this PC only, so nothing
/// in the network can reach it without a tunnel of the user.
/// </summary>
internal sealed class RequestCatcher : IDisposable
{
    public const int MostBytes = 5 * 1024 * 1024;
    private const int MostHead = 64 * 1024;
    private const int MostKept = 100;
    private const int MostAtOnce = 32;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Lock _lock = new();
    private readonly List<CaughtRequest> _caught = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _free = new(MostAtOnce);
    private readonly List<TcpListener> _listeners = [];
    private int _last;

    /// <exception cref="SocketException">No port is free.</exception>
    public RequestCatcher(int port, int tries = 10)
    {
        for (; ; port++, tries--)
        {
            try
            {
                Listen(IPAddress.Loopback, port);
                Port = ((IPEndPoint)_listeners[0].LocalEndpoint).Port;
                break;
            }
            catch (SocketException) when (tries > 1)
            {
                // Somebody else has it, so the next one is tried.
            }
        }

        try
        {
            // Some programs only try this one for localhost.
            Listen(IPAddress.IPv6Loopback, Port);
        }
        catch (SocketException)
        {
            // Then the other one has to do.
        }

        _listeners.ForEach(listener => _ = AcceptAsync(listener));
    }

    public int Port { get; }

    /// <summary>What it answers with.</summary>
    public int Status { get; set; } = 200;

    /// <summary>The newest first.</summary>
    public IReadOnlyList<CaughtRequest> Caught()
    {
        lock (_lock)
        {
            return [.. _caught];
        }
    }

    public void Forget(int? id)
    {
        lock (_lock)
        {
            _caught.RemoveAll(one => id is null || one.Id == id);
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listeners.ForEach(listener => listener.Dispose());
    }

    private void Listen(IPAddress address, int port)
    {
        var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };

        try
        {
            listener.Start();
        }
        catch (SocketException)
        {
            listener.Dispose();
            throw;
        }

        _listeners.Add(listener);
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await _free.WaitAsync(_stop.Token);
                _ = TakeAsync(await listener.AcceptTcpClientAsync(_stop.Token));
            }
            catch (Exception problem) when (problem is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                if (_stop.IsCancellationRequested)
                {
                    return;
                }

                _free.Release();
            }
        }
    }

    private async Task TakeAsync(TcpClient client)
    {
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        ending.CancelAfter(Limit);

        try
        {
            using (client)
            {
                await using var stream = client.GetStream();

                if (await ReadAsync(stream, ending.Token) is { } request)
                {
                    lock (_lock)
                    {
                        _caught.Insert(0, request with { Id = ++_last });

                        if (_caught.Count > MostKept)
                        {
                            _caught.RemoveAt(MostKept);
                        }
                    }

                    await stream.WriteAsync(Answer(Status), ending.Token);
                }
                else
                {
                    await stream.WriteAsync(Answer(400), ending.Token);
                }
            }
        }
        catch (Exception problem) when (problem is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Whoever sent it is gone.
        }
        finally
        {
            _free.Release();
        }
    }

    private static byte[] Answer(int status)
    {
        var text = status == 204 ? "" : ((HttpStatusCode)status).ToString();
        return Encoding.ASCII.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"HTTP/1.1 {status} {text}\r\nContent-Type: text/plain\r\n{(status == 204 ? "" : $"Content-Length: {text.Length}\r\n")}Connection: close\r\n\r\n{text}"));
    }

    /// <returns>Null when it is no HTTP.</returns>
    private static async Task<CaughtRequest?> ReadAsync(NetworkStream stream, CancellationToken stop)
    {
        var buffer = new byte[MostHead];
        var filled = 0;
        int end;

        while ((end = buffer.AsSpan(0, filled).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (filled == buffer.Length || await stream.ReadAsync(buffer.AsMemory(filled), stop) is not (> 0 and var read))
            {
                return null;
            }

            filled += read;
        }

        var lines = Encoding.UTF8.GetString(buffer, 0, end).Split("\r\n");

        if (lines[0].Split(' ') is not [var method, var target, ['H', 'T', 'T', 'P', '/', ..]])
        {
            return null;
        }

        var headers = lines.Skip(1)
            .Select(line => (line, colon: line.IndexOf(':')))
            .Where(line => line.colon > 0)
            .Select(line => KeyValuePair.Create(line.line[..line.colon].Trim(), line.line[(line.colon + 1)..].Trim()))
            .ToArray();
        var request = new CaughtRequest(0, DateTime.UtcNow, method, target, headers, [], IsCut: false);

        if ("100-continue".Equals(request["Expect"], StringComparison.OrdinalIgnoreCase))
        {
            await stream.WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray(), stop);
        }

        var rest = new BodyReader(stream, buffer.AsMemory((end + 4)..filled));
        var isChunked = request["Transfer-Encoding"]?.Contains("chunked", StringComparison.OrdinalIgnoreCase) == true;
        var (body, isCut) = isChunked ? await rest.ReadChunksAsync(MostBytes, stop)
            : long.TryParse(request["Content-Length"], NumberStyles.None, CultureInfo.InvariantCulture, out var length) ? await rest.ReadAsync(length, MostBytes, stop)
            : ([], false);

        return request with { Body = body, IsCut = isCut };
    }

    /// <summary>What comes after the headers. A part of it was read together with them.</summary>
    private sealed class BodyReader(NetworkStream stream, ReadOnlyMemory<byte> first)
    {
        private readonly byte[] _buffer = new byte[16 * 1024];
        private ReadOnlyMemory<byte> _ready = first;

        /// <summary>Reads all of it, also what isn't kept, because otherwise the sender would see an error.</summary>
        public async Task<(byte[] Body, bool IsCut)> ReadAsync(long length, int most, CancellationToken stop)
        {
            using var kept = new MemoryStream();
            await CopyAsync(length, kept, most, stop);
            return (kept.ToArray(), length > most);
        }

        public async Task<(byte[] Body, bool IsCut)> ReadChunksAsync(int most, CancellationToken stop)
        {
            using var kept = new MemoryStream();
            var all = 0L;

            while (long.TryParse((await ReadLineAsync(stop)).Split(';')[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size) && size > 0)
            {
                await CopyAsync(size, kept, most, stop);
                await ReadLineAsync(stop);
                all += size;
            }

            return (kept.ToArray(), all > most);
        }

        private async Task CopyAsync(long length, MemoryStream kept, int most, CancellationToken stop)
        {
            while (length > 0 && await FillAsync(stop))
            {
                var part = _ready[..(int)Math.Min(length, _ready.Length)];
                kept.Write(part.Span[..(int)Math.Min(part.Length, most - kept.Length)]);
                _ready = _ready[part.Length..];
                length -= part.Length;
            }
        }

        private async Task<string> ReadLineAsync(CancellationToken stop)
        {
            const int longest = 1024;
            var line = new StringBuilder();

            while (line.Length < longest && await FillAsync(stop))
            {
                var letter = (char)_ready.Span[0];
                _ready = _ready[1..];

                if (letter == '\n')
                {
                    break;
                }

                line.Append(letter);
            }

            return line.ToString().TrimEnd('\r');
        }

        private async Task<bool> FillAsync(CancellationToken stop)
        {
            if (_ready.Length == 0)
            {
                _ready = _buffer.AsMemory(0, await stream.ReadAsync(_buffer, stop));
            }

            return _ready.Length > 0;
        }
    }
}
