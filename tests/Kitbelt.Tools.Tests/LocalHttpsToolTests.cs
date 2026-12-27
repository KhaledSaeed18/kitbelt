using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Kitbelt.Tools.LocalHttps;
using Kitbelt.Tools.Webhooks;

namespace Kitbelt.Tools.Tests;

public class LocalHttpsToolTests
{
    [Theory]
    [InlineData("shop.test", true)]
    [InlineData("api.shop.localhost", true)]
    [InlineData("shop.com", false)]
    [InlineData("test", false)]
    [InlineData("shop.test\n", false)]
    [InlineData("shop.test evil.com", false)]
    [InlineData("*.test", false)]
    [InlineData("-a.test", false)]
    public void Takes_only_names_that_are_never_a_real_site(string name, bool isName) => Assert.Equal(isName, LocalSiteFile.IsName(name));

    [Fact]
    public void Reads_what_was_typed()
    {
        Assert.Equal(new LocalSite("shop.test", 3000, IsOn: true), LocalHttpsTool.Read(" https://Shop.test/ ", ":3000").Site);
        Assert.Contains(".test or .localhost", LocalHttpsTool.Read("shop.com", "3000").Problem, StringComparison.Ordinal);
        Assert.Contains("port", LocalHttpsTool.Read("shop.test", "443").Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_the_names_and_leaves_out_others()
    {
        var folder = Directory.CreateTempSubdirectory("kitbelt-");

        try
        {
            var file = new LocalSiteFile(folder.FullName);
            var site = new LocalSite("shop.test", 3000, IsOn: true);

            Assert.Null(file.Replace(null, site));
            Assert.Equal([site], new LocalSiteFile(folder.FullName).Read());
            Assert.Contains("already", file.Replace(null, site with { Port = 1 }), StringComparison.Ordinal);
            Assert.Null(file.Replace(site, site with { Name = "a.localhost", IsOn = false }));
            Assert.Equal(["a.localhost, off"], LocalHttpsTool.List(file, [], null)[0].Rows.Select(row => $"{row.Name[8..]}, {row.Mark}"));

            File.WriteAllText(file.Path, """{ "sites": [ { "name": "bank.com", "port": 1, "isOn": true }, null ] }""");
            Assert.Empty(new LocalSiteFile(folder.FullName).Read());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_certificate_is_good_for_its_name_and_nothing_else()
    {
        using var certificate = SiteCertificates.Create("shop.test", DateTimeOffset.UtcNow);

        Assert.True(certificate.MatchesHostname("shop.test"));
        Assert.False(certificate.MatchesHostname("api.shop.test"));
        Assert.False(certificate.Extensions.OfType<X509BasicConstraintsExtension>().Single().CertificateAuthority);
        Assert.Equal("1.3.6.1.5.5.7.3.1", certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single().EnhancedKeyUsages[0].Value);
    }

    [Fact]
    public async Task Hands_a_secure_connection_to_the_server()
    {
        using var made = SiteCertificates.Create("shop.test", DateTimeOffset.UtcNow);
        using var certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null);
        using var server = new RequestCatcher(0, tries: 1);
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var closed = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();

        using var door = new HttpsDoor(0) { Sites = new Dictionary<string, DoorSite> { ["shop.test"] = new(server.Port, certificate), ["off.test"] = new(closed, certificate) } };

        Assert.StartsWith("HTTP/1.1 200", await Ask("shop.test", "shop.test"), StringComparison.Ordinal);
        Assert.Equal(("/cart", "shop.test"), (server.Caught()[0].Target, server.Caught()[0]["Host"]));
        Assert.Contains($"Nothing answers on port {closed}", await Ask("off.test", "shop.test"), StringComparison.Ordinal);
        await Assert.ThrowsAnyAsync<Exception>(() => Ask("other.test", "other.test"));
        Assert.StartsWith("HTTP/1.1 200", await Ask("SHOP.test", "shop.test"), StringComparison.Ordinal);

        async Task<string> Ask(string name, string certificateName)
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, door.Port);
            await using var secure = new SslStream(client.GetStream(), false, (_, given, _, _) => ((X509Certificate2)given!).MatchesHostname(certificateName));
            await secure.AuthenticateAsClientAsync(name);
            await secure.WriteAsync(Encoding.ASCII.GetBytes($"GET /cart HTTP/1.1\r\nHost: {name}\r\n\r\n"));
            using var reader = new StreamReader(secure);
            return await reader.ReadToEndAsync();
        }
    }
}
