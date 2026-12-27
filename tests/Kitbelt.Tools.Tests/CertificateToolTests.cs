using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Kitbelt.Core;
using Kitbelt.Tools.Certificates;

namespace Kitbelt.Tools.Tests;

public sealed class CertificateToolTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("kitbelt-cert-");
    private readonly ECDsa _rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly RSA _key = RSA.Create(2048);
    private readonly X509Certificate2 _root;
    private readonly X509Certificate2 _server;

    public CertificateToolTests()
    {
        var root = new CertificateRequest("CN=Test root, O=Kitbelt tests", _rootKey, HashAlgorithmName.SHA256);
        root.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        _root = root.CreateSelfSigned(Now.AddYears(-1), Now.AddYears(5));

        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("shop.example");
        names.AddDnsName("*.shop.example");
        names.AddIpAddress(IPAddress.Loopback);
        var server = new CertificateRequest("CN=shop.example", _key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        server.CertificateExtensions.Add(names.Build());
        server.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new("1.3.6.1.5.5.7.3.1")], false));
        _server = server.Create(_root.SubjectName, X509SignatureGenerator.CreateForECDsa(_rootKey), Now.AddDays(-10), Now.AddDays(80), [1, 2, 3]);
    }

    public void Dispose()
    {
        _root.Dispose();
        _server.Dispose();
        _rootKey.Dispose();
        _key.Dispose();
        _folder.Delete(recursive: true);
    }

    [Fact]
    public void Shows_what_is_in_it()
    {
        var ran = Run(_server.ExportCertificatePem());

        Assert.StartsWith("For            shop.example\nHosts          shop.example\n               *.shop.example\n               127.0.0.1\nSigned by      Test root, Kitbelt tests\n", ran.Text);
        Assert.Contains("\nUsed for       servers\nKey            RSA, 2048 bits\n", ran.Text);
        Assert.Contains("\nSerial number  010203\n", ran.Text);
        Assert.Contains(_server.GetCertHashString(HashAlgorithmName.SHA256), ran.Text);
        Assert.Equal(("80 days left", false), (ran.Note, ran.IsNo));
    }

    [Fact]
    public void Reads_a_chain()
    {
        var ran = Run($"Subject: shop\n{_server.ExportCertificatePem()}\n{_root.ExportCertificatePem()}\n");

        Assert.Equal("2 certificates", ran.Note);
        Assert.Contains("Signed by      itself", ran.Text);
        Assert.Contains("Used for       signing other certificates\nKey            Elliptic curve, 256 bits", ran.Text);
    }

    [Fact]
    public void Reads_every_kind_of_file()
    {
        var expected = Run(_server.ExportCertificatePem()).Text;
        var path = Path.Combine(_folder.FullName, "a b.crt");

        File.WriteAllBytes(path, _server.RawData);
        Assert.Equal(expected, Run($"\"{path}\"").Text);

        File.WriteAllText(path, _server.ExportCertificatePem());
        Assert.Equal(expected, Run(path).Text);

        Assert.Equal(expected, Run(Convert.ToBase64String(_server.RawData)).Text);
        Assert.Equal(expected, CertificateTool.Run(new("", "", new Dictionary<string, string>()) { Data = new MemoryStream(_server.RawData) }, Now).Text);
    }

    [Theory]
    [InlineData(-10.5, "Valid in less than a day", true)]
    [InlineData(79.5, "Less than a day left", false)]
    [InlineData(81.5, "Expired 1 day ago", true)]
    [InlineData(1080, "Expired 1,000 days ago", true)]
    public void Tells_whether_it_is_valid(double days, string note, bool isNo)
    {
        var ran = Run(_server.ExportCertificatePem(), Now.AddDays(days));

        Assert.Equal((note, isNo), (ran.Note, ran.IsNo));
    }

    [Fact]
    public void Says_what_isnt_a_certificate()
    {
        Assert.StartsWith("This is a private key", Run(_key.ExportPkcs8PrivateKeyPem()).Problem?.Message);
        Assert.StartsWith("This is a request", Run(new CertificateRequest("CN=a", _key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSigningRequestPem()).Problem?.Message);
        Assert.StartsWith("This is a public key", Run(_key.ExportSubjectPublicKeyInfoPem()).Problem?.Message);
        Assert.StartsWith("This isn't all", Run(_server.ExportCertificatePem()[..200]).Problem?.Message);
        Assert.StartsWith("This isn't a certificate", Run("hello there").Problem?.Message);

        using var own = _server.CopyWithPrivateKey(_key);
        var path = Path.Combine(_folder.FullName, "a.pfx");
        File.WriteAllBytes(path, own.Export(X509ContentType.Pfx, "x"));
        Assert.StartsWith("This file also holds a private key", Run(path).Problem?.Message);
    }

    private static TextResult Run(string text, DateTimeOffset? now = null) => CertificateTool.Run(new(text, "", new Dictionary<string, string>()), now ?? Now);
}
