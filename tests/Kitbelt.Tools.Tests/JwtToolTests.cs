using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;
using Kitbelt.Tools.Jwt;

namespace Kitbelt.Tools.Tests;

[Collection(Alone.Name)]
public class JwtToolTests
{
    // The first example in RFC 7515, which says what a signature is.
    private const string Example = "eyJ0eXAiOiJKV1QiLA0KICJhbGciOiJIUzI1NiJ9"
        + ".eyJpc3MiOiJqb2UiLA0KICJleHAiOjEzMDA4MTkzODAsDQogImh0dHA6Ly9leGFtcGxlLmNvbS9pc19yb290Ijp0cnVlfQ"
        + ".dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";

    private const string ExampleSecret =
        "AyM1SysPpbyDfgZld3umj1qzKObwVMkoqQ-EstJQLr_T-1qS0gZH75aKtMN3Yj0iPS4hcgUuTwjAzZr1Z9CAow";

    private static readonly Moment Now = new(1797768000, 0);

    [Fact]
    public void Shows_all_three_parts() => Assert.Equal(
        """
        // Header
        {
          "typ": "JWT",
          "alg": "HS256"
        }

        // Payload
        {
          "iss": "joe",
          "exp": 1300819380, // 15 years ago, 2011-03-22 18:43
          "http://example.com/is_root": true
        }

        // Signature
        Not checked. That needs the secret.
        """.ReplaceLineEndings("\n"),
        Run(Example).Text);

    [Fact]
    public void Shows_one_part_as_plain_json()
    {
        Assert.Equal("{\n  \"typ\": \"JWT\",\n  \"alg\": \"HS256\"\n}", Run(Example, part: "Only the header").Text);
        Assert.DoesNotContain("//", Run(Example, part: "Only the payload").Text.Replace("http://", ""));
    }

    [Theory]
    [InlineData("Bearer {0}")]
    [InlineData("Authorization: Bearer {0}\n")]
    [InlineData("\"{0}\",")]
    [InlineData("  {0}  ")]
    public void Reads_a_token_with_something_around_it(string around) =>
        Assert.Contains("\"joe\"", Run(string.Format(null, around, Example)).Text);

    [Fact]
    public void Reads_a_token_with_line_breaks() =>
        Assert.Contains("Valid.", Run(string.Join('\n', Example.Chunk(40).Select(line => new string(line))), ExampleSecret).Text);

    [Theory]
    [InlineData(ExampleSecret)]
    [InlineData($$"""{"kty":"oct","k":"{{ExampleSecret}}"}""")]
    [InlineData($$"""{"keys":[{"kty":"oct","k":"{{ExampleSecret}}"}]}""")]
    public void Checks_the_example_of_the_standard(string key) => Assert.Contains("Valid.", Run(Example, key).Text);

    [Theory]
    [InlineData("HS256")]
    [InlineData("HS384")]
    [InlineData("HS512")]
    public void Checks_a_secret(string algorithm)
    {
        var token = Sign(algorithm, "{}", data => CryptographicOperations.HmacData(HashOf(algorithm), "my secret"u8, data));

        Assert.Equal("Signature is valid", Run(token, "my secret").Note);
        Assert.Equal("Signature is valid", Run(token, "bXkgc2VjcmV0").Note);
        Assert.Equal("Signature is wrong", Run(token, "my other secret").Note);
        Assert.Equal("Signature not checked", Run(token).Note);
    }

    [Theory]
    [InlineData("RS256")]
    [InlineData("RS384")]
    [InlineData("RS512")]
    [InlineData("PS256")]
    [InlineData("PS384")]
    [InlineData("PS512")]
    public void Checks_an_rsa_key_in_every_form(string algorithm)
    {
        using var rsa = RSA.Create(2048);
        using var other = RSA.Create(2048);
        var padding = algorithm[0] == 'P' ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
        var token = Sign(algorithm, "{}", data => rsa.SignData(data, HashOf(algorithm), padding), "\"kid\":\"b\"");
        var numbers = rsa.ExportParameters(false);
        var jwk = $$"""{"kty":"RSA","kid":"b","n":"{{Base64Url.EncodeToString(numbers.Modulus)}}","e":"AQAB"}""";
        var request = new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        string[] keys =
        [
            rsa.ExportSubjectPublicKeyInfoPem(),
            rsa.ExportSubjectPublicKeyInfoPem().ReplaceLineEndings(" "),
            rsa.ExportSubjectPublicKeyInfoPem().ReplaceLineEndings("\\n"),
            Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()),
            rsa.ExportRSAPublicKeyPem(),
            rsa.ExportRSAPrivateKeyPem(),
            rsa.ExportPkcs8PrivateKeyPem(),
            certificate.ExportCertificatePem(),
            jwk,
            $$"""{"keys":[{"kty":"RSA","kid":"a"},{{jwk}}]}""",
        ];

        Assert.All(keys, key => Assert.Equal("Signature is valid", Run(token, key).Note));
        Assert.Equal("Signature is wrong", Run(token, other.ExportSubjectPublicKeyInfoPem()).Note);
    }

    [Theory]
    [InlineData("ES256", "nistP256", "P-256")]
    [InlineData("ES384", "nistP384", "P-384")]
    [InlineData("ES512", "nistP521", "P-521")]
    public void Checks_a_curve_key_in_every_form(string algorithm, string curve, string name)
    {
        using var key = ECDsa.Create(ECCurve.CreateFromFriendlyName(curve));
        var token = Sign(algorithm, "{}", data => key.SignData(data, HashOf(algorithm)));
        var point = key.ExportParameters(false).Q;
        var (x, y) = (Base64Url.EncodeToString(point.X), Base64Url.EncodeToString(point.Y));

        string[] keys =
        [
            key.ExportSubjectPublicKeyInfoPem(),
            key.ExportECPrivateKeyPem(),
            key.ExportPkcs8PrivateKeyPem(),
            $$"""{"kty":"EC","crv":"{{name}}","x":"{{x}}","y":"{{y}}"}""",
        ];

        Assert.All(keys, form => Assert.Equal("Signature is valid", Run(token, form).Note));

        using var wrongSize = ECDsa.Create(algorithm == "ES256" ? ECCurve.NamedCurves.nistP384 : ECCurve.NamedCurves.nistP256);
        Assert.Contains("bits", Run(token, wrongSize.ExportSubjectPublicKeyInfoPem()).Problem?.Message);
    }

    [Theory]
    [InlineData("""{"exp":1797768000}""", "Expired")]
    [InlineData("""{"exp":1797768001}""", "Signature is valid")]
    [InlineData("""{"exp":1797768100.5,"nbf":1797768001}""", "Not valid yet")]
    [InlineData("""{"exp":"soon"}""", "Signature is valid")]
    [InlineData("""{"exp":1e400}""", "Signature is valid")]
    public void Tells_whether_it_counts_now(string payload, string note) => Assert.Equal(note, Run(WithSecret(payload), "s").Note);

    [Fact]
    public void A_wrong_signature_matters_more_than_the_time() =>
        Assert.Equal("Signature is wrong", Run(WithSecret("""{"exp":1}"""), "x").Note);

    [Fact]
    public void Notices_milliseconds() =>
        Assert.Contains("needs seconds", Run(WithSecret("""{"exp":1797768000000}""")).Text);

    [Theory]
    [InlineData("none")]
    [InlineData("None")]
    [InlineData("HS256")]
    public void Never_trusts_a_token_without_a_signature(string algorithm)
    {
        var result = Run(Sign(algorithm, "{}", _ => []), "s");

        Assert.Equal("No signature", result.Note);
        Assert.Contains("Missing.", result.Text);
    }

    [Fact]
    public void Never_takes_a_public_key_for_a_secret()
    {
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportSubjectPublicKeyInfoPem();
        var token = Sign("HS256", "{}", data => HMACSHA256.HashData(Encoding.UTF8.GetBytes(pem), data));

        Assert.Contains("not a public key", Run(token, pem).Problem?.Message);
    }

    [Fact]
    public void Says_what_it_cannot_check() =>
        Assert.Contains("can't check EdDSA", Run(Sign("EdDSA", "{}", _ => [1]), "key").Text);

    [Fact]
    public void Shows_the_header_of_an_encrypted_token()
    {
        var result = Run(Base64Url.EncodeToString("""{"alg":"dir","enc":"A256GCM"}"""u8) + "..aa.bb.cc");

        Assert.Contains("A256GCM", result.Text);
        Assert.Equal("Encrypted", result.Note);
    }

    [Theory]
    [InlineData("hello", 0, "three parts")]
    [InlineData("  a.b", 2, "this has 2")]
    [InlineData("a b.c", 0, "this has 2")]
    [InlineData("e!J9.e30.", 1, "can't contain !")]
    [InlineData("e30.e 3+0.", 7, "can't contain +")]
    [InlineData("e30.W10.", 4, "payload")]
    [InlineData("aaaa.e30.", 0, "header")]
    [InlineData("e30.e30.a", 8, "missing or was changed")]
    [InlineData("\"", 1, "three parts")]
    public void Explains_a_mistake(string text, int position, string message)
    {
        var problem = Run(text).Problem;

        Assert.Equal(position, problem?.Position);
        Assert.Contains(message, problem?.Message);
    }

    [Theory]
    [InlineData("secret")]
    [InlineData("-----BEGIN PUBLIC KEY-----")]
    [InlineData("-----BEGIN PUBLIC KEY-----AAAA-----END PUBLIC KEY-----")]
    [InlineData("-----BEGIN CERTIFICATE-----AAAA-----END CERTIFICATE-----")]
    [InlineData("{\"kty\":")]
    [InlineData("{}")]
    [InlineData("{\"n\":\"!\"}")]
    [InlineData("{\"n\":\"\",\"e\":\"\"}")]
    [InlineData("{\"keys\":[]}")]
    [InlineData("{\"keys\":[1,2]}")]
    [InlineData("{\"crv\":\"P-256\",\"x\":\"AA\",\"y\":\"AA\"}")]
    public void Explains_a_key_that_does_not_fit(string key)
    {
        Assert.True(Run(Sign("RS256", "{}", _ => [1]), key).Problem?.InField);
        Assert.True(Run(Sign("ES256", "{}", _ => [1]), key).Problem?.InField);
    }

    [Theory]
    [InlineData("{not json}")]
    [InlineData("\"quoted\"")]
    [InlineData("back\\nslash")]
    [InlineData(" spaces ")]
    public void Takes_a_secret_exactly_as_typed(string secret)
    {
        var token = Sign("HS256", "{}", data => HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), data));

        Assert.Equal("Signature is valid", Run(token, secret).Note);
    }

    [Fact]
    public void Is_quick_with_many_spaces()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Assert.NotNull(Run("a" + new string(' ', 200_000) + "b").Problem);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"It took {clock.Elapsed}.");
    }

    private static string WithSecret(string payload) => Sign("HS256", payload, data => HMACSHA256.HashData("s"u8, data));

    private static string Sign(string algorithm, string payload, Func<byte[], byte[]> sign, string more = "\"typ\":\"JWT\"")
    {
        var header = $$"""{"alg":"{{algorithm}}",{{more}}}""";
        var signed = $"{Encode(header)}.{Encode(payload)}";

        return $"{signed}.{Base64Url.EncodeToString(sign(Encoding.ASCII.GetBytes(signed)))}";
    }

    private static string Encode(string text) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text));

    private static HashAlgorithmName HashOf(string algorithm) => new("SHA" + algorithm[2..]);

    [Fact]
    public void Answers_no_only_when_a_key_was_given()
    {
        var expired = WithSecret("""{"exp":1797768000}""");
        var valid = WithSecret("{}");

        Assert.False(Run(expired).IsNo);
        Assert.False(Run(valid).IsNo);
        Assert.False(Run(valid, "s").IsNo);
        Assert.True(Run(valid, "x").IsNo);
        Assert.True(Run(expired, "s").IsNo);
    }

    private static TextResult Run(string token, string key = "", string part = "Everything") =>
        JwtTool.Run(new TextInput(token, key, new Dictionary<string, string> { ["part"] = part }), Now, TimeZoneInfo.Utc);
}
