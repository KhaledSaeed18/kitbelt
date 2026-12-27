using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Kitbelt.Tools.HostCheck;

namespace Kitbelt.Tools.Tests;

public class HostCheckToolTests
{
    [Theory]
    [InlineData("example.com", "example.com", null, true)]
    [InlineData(" https://example.com/a?b#c ", "example.com", null, true)]
    [InlineData("http://example.com", "example.com", null, false)]
    [InlineData("example.com:8443", "example.com", 8443, true)]
    [InlineData("localhost:3000", "localhost", 3000, false)]
    [InlineData("https://localhost:3000", "localhost", 3000, true)]
    [InlineData("münchen.de", "xn--mnchen-3ya.de", null, true)]
    public void Knows_what_to_ask(string typed, string host, int? port, bool isSecure) =>
        Assert.Equal((host, port, isSecure), HostCheckTool.Target(typed));

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    public void Knows_what_is_no_host(string typed) => Assert.Null(HostCheckTool.Target(typed));

    [Fact]
    public void Lines_everything_up()
    {
        var now = new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);
        var visit = new HostVisit(443)
        {
            Connected = TimeSpan.FromMilliseconds(20),
            Secured = TimeSpan.FromMilliseconds(30),
            Answered = TimeSpan.FromMilliseconds(40.2),
            Status = "HTTP/1.1 301 Moved",
            Location = "https://www.example.com/",
            Tls = "TLS 1.3",
            Certificate = new("Some CA", ["example.com"], now.AddDays(-1), now.AddDays(9.5), []),
        };

        Assert.Equal(
            """
            Host         example.com
            Addresses    192.0.2.1
                         2001:db8::1
            Answer       HTTP/1.1 301 Moved
            Leads to     https://www.example.com/
            Time         name 10 ms, connection 20 ms, TLS 30 ms, answer 41 ms

            Certificate  trusted
            Valid until  2027-01-05, 9 days left
            Signed by    Some CA
            For          example.com
            Security     TLS 1.3

            MX           10 mail.example.com   (for 5 min)
            """.ReplaceLineEndings("\n"),
            HostCheckTool.Describe(
                "example.com", [IPAddress.Parse("192.0.2.1"), IPAddress.Parse("2001:db8::1")], TimeSpan.FromMilliseconds(10), visit, [new("MX", "10 mail.example.com", 300)], now));
    }

    [Fact]
    public async Task Looks_at_a_certificate_that_nobody_trusts()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=other.test", key, HashAlgorithmName.SHA256);
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-1));
        using var certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();

        var serving = Task.Run(async () =>
        {
            using var client = await server.AcceptTcpClientAsync();
            await using var secure = new SslStream(client.GetStream());
            await secure.AuthenticateAsServerAsync(certificate);
            Assert.True(await secure.ReadAsync(new byte[1024]) > 0);
            await secure.WriteAsync("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray());
        });

        var result = HostCheckTool.Tool.With($"https://localhost:{((IPEndPoint)server.LocalEndpoint).Port}");
        await serving;

        Assert.Contains("HTTP/1.1 200 OK", result.Text, StringComparison.Ordinal);
        Assert.Contains("not trusted: it has run out, and it is for another host, and it is signed by itself", result.Text, StringComparison.Ordinal);
        Assert.True(result.IsNo);
    }
}
