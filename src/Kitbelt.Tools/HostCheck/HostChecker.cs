using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Kitbelt.Tools.HostCheck;

/// <summary>What a server showed when it was asked for its first page.</summary>
internal sealed record HostVisit(int Port)
{
    public TimeSpan Connected { get; init; }

    public TimeSpan? Secured { get; init; }

    public TimeSpan? Answered { get; init; }

    /// <summary>The first line of the answer, such as "HTTP/1.1 200 OK".</summary>
    public string? Status { get; init; }

    /// <summary>Where it sends the visitor.</summary>
    public string? Location { get; init; }

    public string? Tls { get; init; }

    public HostCertificate? Certificate { get; init; }

    /// <summary>Why it went no further.</summary>
    public string? Problem { get; init; }
}

/// <param name="Problems">Why it isn't trusted. Empty when it is.</param>
internal sealed record HostCertificate(string Issuer, IReadOnlyList<string> Names, DateTimeOffset From, DateTimeOffset Until, IReadOnlyList<string> Problems);

/// <summary>Connects to a host as a browser does, and measures each step.</summary>
internal static class HostChecker
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    public static HostVisit Visit(string host, IPAddress address, int port, bool isSecure, CancellationToken stop)
    {
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stop);
        ending.CancelAfter(Limit);
        var visit = new HostVisit(port);

        try
        {
            return Task.Run(async () => await VisitAsync(), CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            return visit with { Problem = stop.IsCancellationRequested ? "Stopped" : $"no answer in {Limit.TotalSeconds:0} seconds" };
        }

        async Task<HostVisit> VisitAsync()
        {
            using var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            var watch = Stopwatch.StartNew();

            try
            {
                await socket.ConnectAsync(address, port, ending.Token);
                visit = visit with { Connected = watch.Elapsed };
                Stream stream = new NetworkStream(socket);

                if (isSecure)
                {
                    watch.Restart();
                    var secure = new SslStream(stream);
                    HostCertificate? certificate = null;

                    await secure.AuthenticateAsClientAsync(
                        new SslClientAuthenticationOptions
                        {
                            TargetHost = host,
                            // It is only looked at, also when it is wrong. Nothing but the request for a page is sent.
                            RemoteCertificateValidationCallback = (_, given, chain, errors) =>
                            {
                                certificate = given is X509Certificate2 found ? Describe(found, chain, errors, DateTimeOffset.UtcNow) : null;
                                return true;
                            },
                        },
                        ending.Token);

                    visit = visit with { Secured = watch.Elapsed, Certificate = certificate, Tls = NameOf(secure.SslProtocol) };
                    stream = secure;
                }

                watch.Restart();
                var name = port is 80 or 443 ? host : $"{host}:{port}";
                await stream.WriteAsync(
                    Encoding.ASCII.GetBytes($"GET / HTTP/1.1\r\nHost: {name}\r\nUser-Agent: Kitbelt\r\nAccept: */*\r\nConnection: close\r\n\r\n"), ending.Token);

                var (status, location, time) = await ReadHeadAsync(stream, watch, ending.Token);
                return visit with { Status = status, Location = location, Answered = time };
            }
            catch (SocketException problem)
            {
                return visit with { Problem = problem.SocketErrorCode == SocketError.ConnectionRefused ? "refuses connections" : "can't be reached" };
            }
            catch (AuthenticationException problem)
            {
                return visit with { Problem = $"no secure connection: {problem.InnerException?.Message ?? problem.Message}" };
            }
            catch (IOException)
            {
                return visit with { Problem = visit.Connected > TimeSpan.Zero ? "closed the connection without an answer" : "can't be reached" };
            }
        }
    }

    private static async Task<(string? Status, string? Location, TimeSpan? Time)> ReadHeadAsync(Stream stream, Stopwatch watch, CancellationToken stop)
    {
        var head = new byte[16 * 1024];
        var length = 0;
        TimeSpan? time = null;

        while (length < head.Length && head.AsSpan(0, length).IndexOf("\r\n\r\n"u8) < 0 && await stream.ReadAsync(head.AsMemory(length), stop) is > 0 and var read)
        {
            time ??= watch.Elapsed;
            length += read;
        }

        var lines = Encoding.Latin1.GetString(head, 0, length).Split("\r\n");
        var location = lines.Skip(1).TakeWhile(line => line.Length > 0).FirstOrDefault(line => line.StartsWith("location:", StringComparison.OrdinalIgnoreCase));

        return (lines[0].StartsWith("HTTP/", StringComparison.Ordinal) ? lines[0] : null, location?["location:".Length..].Trim(), time);
    }

    private static HostCertificate Describe(X509Certificate2 certificate, X509Chain? chain, SslPolicyErrors errors, DateTimeOffset now)
    {
        var names = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().SelectMany(extension => extension.EnumerateDnsNames()).ToArray();
        var problems = new List<string>();
        var isOutdated = now > certificate.NotAfter || now < certificate.NotBefore;

        if (isOutdated)
        {
            problems.Add(now > certificate.NotAfter ? "it has run out" : "it isn't valid yet");
        }

        if (errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch))
        {
            problems.Add("it is for another host");
        }

        var trust = chain?.ChainStatus.Aggregate(X509ChainStatusFlags.NoError, (all, one) => all | one.Status) ?? X509ChainStatusFlags.NoError;

        if ((trust & (X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.PartialChain)) != 0)
        {
            problems.Add(certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData)
                ? "it is signed by itself" : "Windows doesn't know who signed it, or a certificate in between is missing");
        }
        else if (errors.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors) && !isOutdated)
        {
            problems.Add("Windows doesn't trust it");
        }

        return new(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true), names, certificate.NotBefore, certificate.NotAfter, problems);
    }

    private static string NameOf(SslProtocols protocol) => protocol switch
    {
        SslProtocols.Tls13 => "TLS 1.3",
        SslProtocols.Tls12 => "TLS 1.2",
        _ => $"{protocol}, which is old and unsafe",
    };
}
