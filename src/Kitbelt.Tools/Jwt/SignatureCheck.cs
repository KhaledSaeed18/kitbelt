using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Jwt;

/// <summary>Why a key can't be used.</summary>
internal sealed class KeyMistake(string message) : Exception(message);

/// <summary>Checks who made a token, with a secret or a public key in any of the usual forms.</summary>
internal static partial class SignatureCheck
{
    /// <summary>Whether Kitbelt can check tokens that are signed like this.</summary>
    public static bool Knows(string algorithm) => Known().IsMatch(algorithm);

    /// <param name="key">A secret, a PEM text with or without its first and last line, a JWK or a list of them.</param>
    /// <exception cref="KeyMistake">The key doesn't fit, or can't be read.</exception>
    public static bool IsValid(Token token, string key)
    {
        // A secret can hold anything, also quotes or a {, so it is tried as it is first. A public key is
        // never a secret, because then anyone could sign with it.
        var isPublic = Pem().IsMatch(key) || key.Contains("\"kty\"", StringComparison.Ordinal);

        if (token.Algorithm[..2] == "HS" && !isPublic && IsMadeWith(token, Encoding.UTF8.GetBytes(key)))
        {
            return true;
        }

        // Keys in .env files have \n in place of the line ends.
        var text = key.Trim().Trim('"', '\'').Replace("\\n", "\n").Trim();
        var jwk = text.StartsWith('{') ? FindJwk(text, token) : null;

        return token.Algorithm[..2] == "HS"
            ? HasSecret(token, text, jwk)
            : HasPublicKey(token, text, jwk);
    }

    private static bool HasSecret(Token token, string text, JsonItem? jwk)
    {
        if (jwk is not null)
        {
            return IsMadeWith(token, Part(jwk, "k"));
        }

        if (Pem().IsMatch(text))
        {
            throw new KeyMistake($"{token.Algorithm} needs a secret, not a public key.");
        }

        // Many services show a secret as Base64. The wrong way to read it can't give the right signature.
        return IsMadeWith(token, Encoding.UTF8.GetBytes(text))
            || (FromBase64(text) is { } bytes && IsMadeWith(token, bytes));
    }

    private static bool IsMadeWith(Token token, byte[] secret) => CryptographicOperations.FixedTimeEquals(
        CryptographicOperations.HmacData(HashOf(token), secret, token.Signed),
        token.Signature);

    private static bool HasPublicKey(Token token, string text, JsonItem? jwk)
    {
        try
        {
            if (token.Algorithm[..2] == "ES")
            {
                using var curve = jwk is null ? ReadCurve(text, token) : ReadCurve(jwk);

                // Every algorithm goes with one curve. ES512 is the odd one, with 521 bits.
                var size = token.Algorithm switch { "ES256" => 256, "ES384" => 384, _ => 521 };
                return curve.KeySize == size
                    ? curve.VerifyData(token.Signed, token.Signature, HashOf(token))
                    : throw new KeyMistake($"{token.Algorithm} needs a key with {size} bits, and this one has {curve.KeySize}.");
            }

            using var rsa = jwk is null ? ReadRsa(text, token) : ReadRsa(jwk);
            var padding = token.Algorithm[..2] == "PS" ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
            return rsa.VerifyData(token.Signed, token.Signature, HashOf(token), padding);
        }
        catch (Exception problem) when (problem
            is CryptographicException or ArgumentException or PlatformNotSupportedException)
        {
            throw new KeyMistake($"This isn't a key for {token.Algorithm}, or a part of it is missing.");
        }
    }

    private static RSA ReadRsa(string text, Token token)
    {
        var (label, bytes) = ReadPem(text, token);
        var rsa = RSA.Create();

        switch (label)
        {
            case "CERTIFICATE":
                using (var certificate = X509CertificateLoader.LoadCertificate(bytes))
                {
                    rsa.Dispose();
                    return certificate.GetRSAPublicKey() ?? throw new CryptographicException();
                }

            case "RSA PUBLIC KEY":
                rsa.ImportRSAPublicKey(bytes, out _);
                break;
            case "RSA PRIVATE KEY":
                rsa.ImportRSAPrivateKey(bytes, out _);
                break;
            case "PRIVATE KEY":
                rsa.ImportPkcs8PrivateKey(bytes, out _);
                break;
            default:
                rsa.ImportSubjectPublicKeyInfo(bytes, out _);
                break;
        }

        return rsa;
    }

    private static RSA ReadRsa(JsonItem jwk) =>
        RSA.Create(new RSAParameters { Modulus = Part(jwk, "n"), Exponent = Part(jwk, "e") });

    private static ECDsa ReadCurve(string text, Token token)
    {
        var (label, bytes) = ReadPem(text, token);
        var curve = ECDsa.Create();

        switch (label)
        {
            case "CERTIFICATE":
                using (var certificate = X509CertificateLoader.LoadCertificate(bytes))
                {
                    curve.Dispose();
                    return certificate.GetECDsaPublicKey() ?? throw new CryptographicException();
                }

            case "EC PRIVATE KEY":
                curve.ImportECPrivateKey(bytes, out _);
                break;
            case "PRIVATE KEY":
                curve.ImportPkcs8PrivateKey(bytes, out _);
                break;
            default:
                curve.ImportSubjectPublicKeyInfo(bytes, out _);
                break;
        }

        return curve;
    }

    private static ECDsa ReadCurve(JsonItem jwk) => ECDsa.Create(new ECParameters
    {
        Curve = jwk.Find("crv")?.Text switch
        {
            "P-256" => ECCurve.NamedCurves.nistP256,
            "P-384" => ECCurve.NamedCurves.nistP384,
            "P-521" => ECCurve.NamedCurves.nistP521,
            _ => throw new CryptographicException(),
        },
        Q = new ECPoint { X = Part(jwk, "x"), Y = Part(jwk, "y") },
    });

    /// <summary>Some servers show only the part between the first and the last line.</summary>
    private static (string Label, byte[] Bytes) ReadPem(string text, Token token)
    {
        var pem = Pem().Match(text);
        var bytes = FromBase64(pem.Success ? pem.Groups["inside"].Value : text);

        return bytes is { Length: > 0 }
            ? (pem.Groups["label"].Value, bytes)
            : throw new KeyMistake(pem.Success || text.StartsWith("-----", StringComparison.Ordinal)
                ? "This key can't be read. Copy all of it, from the first line to the last."
                : $"{token.Algorithm} needs a public key. It starts with -----BEGIN PUBLIC KEY-----.");
    }

    /// <summary>The key itself, or the one with the right id out of a list, as servers publish them.</summary>
    private static JsonItem FindJwk(string text, Token token)
    {
        JsonItem root;

        try
        {
            root = JsonSource.Read(text).Root;
        }
        catch (JsonMistake mistake)
        {
            throw new KeyMistake($"This key isn't valid JSON. {mistake.Message}");
        }

        if (root.Find("keys") is not { Kind: JsonKind.Array } list)
        {
            return root;
        }

        var keys = list.Entries.Select(entry => entry.Value).ToList();

        return token.Header.Find("kid") is { } id
            ? keys.Find(key => key.Find("kid")?.Text == id.Text)
                ?? throw new KeyMistake($"None of these keys has the id {id.Text}, which is the one in the token.")
            : keys is [var only] ? only
            : throw new KeyMistake("The token doesn't say which of these keys it needs. Paste only one.");
    }

    private static byte[] Part(JsonItem jwk, string name) =>
        (jwk.Find(name) is { Kind: JsonKind.Text } part ? FromBase64(part.Text) : null)
            ?? throw new KeyMistake($"This key doesn't fit, because it has no \"{name}\".");

    /// <summary>Reads Base64 in both of its alphabets, with or without = at the end.</summary>
    private static byte[]? FromBase64(string text)
    {
        var letters = string.Concat(text.Where(letter => !char.IsWhiteSpace(letter)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return Base64Url.IsValid(letters) ? Base64Url.DecodeFromChars(letters) : null;
    }

    private static HashAlgorithmName HashOf(Token token) => new("SHA" + token.Algorithm[2..]);

    [GeneratedRegex(@"^(HS|RS|PS|ES)(256|384|512)\z")]
    private static partial Regex Known();

    [GeneratedRegex(@"-----BEGIN (?<label>[A-Z ]+)-----(?<inside>[^-]*)-----END \k<label>-----")]
    private static partial Regex Pem();
}
