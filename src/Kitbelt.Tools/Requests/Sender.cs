using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Text;

namespace Kitbelt.Tools.Requests;

/// <param name="IsCut">Whether the body was longer than what is kept.</param>
internal sealed record Answer(
    Version Protocol, int Status, string Reason, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[] Body, bool IsCut, TimeSpan Time, Uri Address);

/// <summary>Sends a request, and nothing else than what is written in it.</summary>
internal static class Sender
{
    public const int MostBytes = 20 * 1024 * 1024;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(100);

    /// <exception cref="RequestMistake">There is no answer.</exception>
    public static Answer Send(WrittenRequest written, bool follows, bool trustsAll, CancellationToken stop)
    {
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = follows,
            AutomaticDecompression = DecompressionMethods.All,
            // Otherwise a Cookie header would be left out. And none is kept for the next time.
            UseCookies = false,
        };

        if (trustsAll)
        {
            handler.SslOptions = new SslClientAuthenticationOptions { RemoteCertificateValidationCallback = (_, _, _, _) => true };
        }

        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        using var request = Compose(written);
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stop);
        ending.CancelAfter(Limit);
        var watch = Stopwatch.StartNew();

        try
        {
            // The other way doesn't speak HTTP/2.
            using var response = Task.Run(() => client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ending.Token)).GetAwaiter().GetResult();
            var time = watch.Elapsed;
            var (body, isCut) = Read(response.Content, ending.Token);

            return new(
                response.Version, (int)response.StatusCode, response.ReasonPhrase ?? "",
                [.. response.Headers.NonValidated.Concat(response.Content.Headers.NonValidated).SelectMany(header => header.Value.Select(value => KeyValuePair.Create(header.Key, value)))],
                body, isCut, time, response.RequestMessage!.RequestUri!);
        }
        catch (OperationCanceledException)
        {
            throw new RequestMistake(stop.IsCancellationRequested ? "Stopped." : $"There was no answer in {Limit.TotalSeconds:0} seconds.", 0);
        }
        catch (Exception problem) when (problem is HttpRequestException or IOException)
        {
            throw new RequestMistake(Explain(problem, request.RequestUri!), 0);
        }
    }

    /// <exception cref="RequestMistake">It can't be sent like this.</exception>
    internal static HttpRequestMessage Compose(WrittenRequest written)
    {
        var address = FullAddress(written.Address);

        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new RequestMistake($"\"{written.Address}\" isn't an address. One looks like https://example.com/items.", 0);
        }

        HttpRequestMessage request;

        try
        {
            request = new(new HttpMethod(written.Method), uri) { VersionPolicy = HttpVersionPolicy.RequestVersionOrLower, Version = HttpVersion.Version20 };
        }
        catch (FormatException)
        {
            throw new RequestMistake($"\"{written.Method}\" isn't a method, such as GET or POST.", 0);
        }

        if (written.Body is { } body)
        {
            request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));

            if (written["Content-Type"] is null && body.AsSpan().TrimStart() is ['{' or '[', ..])
            {
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }
        }

        if (written.Bytes is { Length: > 0 } bytes)
        {
            request.Content = new ByteArrayContent(bytes);
        }

        foreach (var (name, value) in written.Headers)
        {
            // Those two are counted while it is sent.
            if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) || name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!request.Headers.TryAddWithoutValidation(name, value) && (request.Content ??= new ByteArrayContent([])) is { } content)
            {
                content.Headers.TryAddWithoutValidation(name, value);
            }
        }

        // Some servers refuse a request without one.
        if (written["User-Agent"] is null)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", "Kitbelt");
        }

        return request;
    }

    /// <summary>Without http:// it is meant too, as in a browser. A server on this PC rarely has a certificate.</summary>
    internal static string FullAddress(string address) =>
        address.Contains("://", StringComparison.Ordinal) ? address : IsHere(address) ? $"http://{address}" : $"https://{address}";

    private static bool IsHere(string address)
    {
        var host = address.Split('/', ':', '?')[0];
        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var number) && IPAddress.IsLoopback(number));
    }

    private static (byte[] Body, bool IsCut) Read(HttpContent content, CancellationToken stop)
    {
        using var from = content.ReadAsStream(stop);
        using var to = new MemoryStream();
        var part = new byte[81920];

        while (to.Length <= MostBytes && from.ReadAsync(part, stop).AsTask().GetAwaiter().GetResult() is > 0 and var count)
        {
            to.Write(part, 0, count);
        }

        var isCut = to.Length > MostBytes;
        return (isCut ? to.GetBuffer()[..MostBytes] : to.ToArray(), isCut);
    }

    private static string Explain(Exception problem, Uri address) => (problem as HttpRequestException)?.HttpRequestError switch
    {
        HttpRequestError.NameResolutionError => $"There is no host {address.Host}, or no connection to the internet.",
        HttpRequestError.ConnectionError when address.IsLoopback => $"Nothing answers on port {address.Port} of this PC. Is the server running?",
        HttpRequestError.ConnectionError => $"{address.Host} doesn't answer on port {address.Port}.",
        HttpRequestError.SecureConnectionError when problem.InnerException is AuthenticationException inner =>
            $"The certificate of {address.Host} isn't trusted. {inner.Message}",
        HttpRequestError.SecureConnectionError => $"{address.Host} doesn't speak HTTPS on port {address.Port}. Try http://.",
        _ => $"The answer broke off. {problem.Message}",
    };
}
