using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.Certificates;

/// <summary>Shows who a certificate is for, who signed it and how long it is valid.</summary>
public static class CertificateTool
{
    private const string Header = "-----BEGIN ";

    // A chain has three or four. Far more is a list of all that a PC trusts, which also works.
    private const int LargestFile = 5_000_000;

    public static TextTool Tool { get; } = new()
    {
        Id = "certificates",
        Command = "cert",
        Name = "Certificates",
        Description = "Read what is inside a certificate",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uEB95",
        OtherWords = ["x509", "pem", "crt", "ssl", "cert", "public key"],
        InputHint = "Paste a certificate, or the path of its file",
        TakesBytes = true,
        OpensFiles = true,
        KeepLines = true,
        Fits = text => text.AsSpan().TrimStart().StartsWith("-----BEGIN CERTIFICATE-----"),
        Run = input => Run(input, DateTimeOffset.UtcNow),
    };

    internal static TextResult Run(TextInput input, DateTimeOffset now)
    {
        byte[]? bytes = null;

        try
        {
            if (input.Data is not null || TypedFile.In(input.Text) is not null)
            {
                using var data = input.Data ?? TypedFile.OpenShared(TypedFile.In(input.Text)!);
                using var copy = new MemoryStream();
                data.CopyTo(copy);
                bytes = copy.ToArray();
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return Problem($"Kitbelt can't read this file. {problem.Message}");
        }

        var text = bytes is null ? input.Text : IsText(bytes) ? Encoding.UTF8.GetString(bytes) : null;

        if (text is not null && string.IsNullOrWhiteSpace(text))
        {
            return TextResult.Empty;
        }

        if (bytes?.Length > LargestFile)
        {
            return Problem("This file is too large for a certificate.");
        }

        var found = new List<X509Certificate2>();

        try
        {
            if (text is null)
            {
                found.Add(X509CertificateLoader.LoadCertificate(bytes!));
            }
            else if (text.Contains(Header))
            {
                var labels = ReadPem(text, found);

                if (found.Count == 0)
                {
                    return Problem(
                        labels.Exists(label => label.Contains("PRIVATE KEY")) ? "This is a private key, and not a certificate. Don't give it to anybody."
                        : labels.Exists(label => label.Contains("REQUEST")) ? "This is a request for a certificate, and not a certificate yet."
                        : labels.Count > 0 ? $"This is a {labels[0].ToLowerInvariant()}, and not a certificate."
                        : "This isn't all of the certificate. It ends with -----END CERTIFICATE-----.");
                }
            }
            else
            {
                found.Add(X509CertificateLoader.LoadCertificate(Convert.FromBase64String(text)));
            }

            return new(string.Join("\n\n", found.Select(certificate => Describe(certificate, now))))
            {
                Note = found.Count > 1 ? $"{found.Count} certificates" : Validity(found[0], now),
                IsNo = found.Exists(certificate => now > certificate.NotAfter || now < certificate.NotBefore),
            };
        }
        catch (Exception problem) when (problem is CryptographicException or FormatException)
        {
            return Problem(bytes is not null && IsPfx(bytes)
                ? "This file also holds a private key, and needs its password. Kitbelt only reads certificates."
                : "This isn't a certificate that Kitbelt can read.");
        }
        finally
        {
            found.ForEach(certificate => certificate.Dispose());
        }
    }

    /// <returns>What everything in the text is called.</returns>
    private static List<string> ReadPem(string text, List<X509Certificate2> found)
    {
        var labels = new List<string>();
        var rest = text.AsSpan();

        while (PemEncoding.TryFind(rest, out var fields))
        {
            var label = rest[fields.Label].ToString();
            labels.Add(label);

            if (label is "CERTIFICATE" or "X509 CERTIFICATE" or "TRUSTED CERTIFICATE")
            {
                found.Add(X509CertificateLoader.LoadCertificate(Convert.FromBase64String(rest[fields.Base64Data].ToString())));
            }

            rest = rest[fields.Location.End..];
        }

        return labels;
    }

    private static string Describe(X509Certificate2 certificate, DateTimeOffset now)
    {
        var names = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .SelectMany(extension => extension.EnumerateDnsNames().Concat(extension.EnumerateIPAddresses().Select(address => address.ToString())))
            .Distinct().ToList();
        var uses = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>()
            .SelectMany(extension => extension.EnhancedKeyUsages.Cast<Oid>()).Select(Use).ToList();
        var signs = certificate.Extensions.OfType<X509BasicConstraintsExtension>().Any(extension => extension.CertificateAuthority);
        var isOwn = certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);

        var lines = new List<(string Name, string Value)>
        {
            ("For", NameOf(certificate.SubjectName)),
            ("Hosts", string.Join("\n", names)),
            ("Signed by", isOwn ? "itself" : NameOf(certificate.IssuerName)),
            ("Valid from", Date(certificate.NotBefore)),
            ("Valid until", $"{Date(certificate.NotAfter)}, {Validity(certificate, now).ToLowerInvariant()}"),
            ("Used for", string.Join(", ", signs ? uses.Prepend("signing other certificates") : uses)),
            ("Key", Key(certificate)),
            ("Signature", certificate.SignatureAlgorithm.FriendlyName ?? certificate.SignatureAlgorithm.Value ?? ""),
            ("Serial number", certificate.SerialNumber),
            ("SHA-256", certificate.GetCertHashString(HashAlgorithmName.SHA256)),
            ("SHA-1", certificate.GetCertHashString(HashAlgorithmName.SHA1)),
        };

        lines.RemoveAll(line => line.Value.Length == 0);
        var width = lines.Max(line => line.Name.Length) + 2;
        return string.Join('\n', lines.Select(line => line.Name.PadRight(width) + line.Value.Replace("\n", "\n" + new string(' ', width))));
    }

    private static string Validity(X509Certificate2 certificate, DateTimeOffset now)
    {
        var isEarly = now < certificate.NotBefore;
        var length = isEarly ? certificate.NotBefore - now.LocalDateTime : certificate.NotAfter - now.LocalDateTime;
        var days = (int)Math.Abs(length.TotalDays);
        var time = days switch { 0 => "less than a day", 1 => "1 day", _ => string.Create(CultureInfo.InvariantCulture, $"{days:N0} days") };

        return isEarly ? $"Valid in {time}" : length < TimeSpan.Zero ? $"Expired {time} ago" : $"{char.ToUpperInvariant(time[0])}{time[1..]} left";
    }

    private static string Date(DateTime local) => local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The name with the organization, or everything when it has neither.</summary>
    private static string NameOf(X500DistinguishedName name)
    {
        var parts = name.EnumerateRelativeDistinguishedNames()
            .Where(part => !part.HasMultipleElements)
            .Select(part => (part.GetSingleElementType().Value, Text: part.GetSingleElementValue())).ToList();
        var common = parts.LastOrDefault(part => part.Value == "2.5.4.3").Text;
        var organization = parts.LastOrDefault(part => part.Value == "2.5.4.10").Text;
        var shown = string.Join(", ", new[] { common, organization }.Where(part => !string.IsNullOrEmpty(part)).Distinct());

        return shown.Length > 0 ? shown : name.Name.Length > 0 ? name.Name : "nobody named";
    }

    private static string Key(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPublicKey();
        using var curve = rsa is null ? certificate.GetECDsaPublicKey() : null;

        return rsa is not null ? $"RSA, {rsa.KeySize} bits"
            : curve is not null ? $"Elliptic curve, {curve.KeySize} bits"
            : certificate.PublicKey.Oid.FriendlyName ?? certificate.PublicKey.Oid.Value ?? "";
    }

    private static string Use(Oid use) => use.Value switch
    {
        "1.3.6.1.5.5.7.3.1" => "servers",
        "1.3.6.1.5.5.7.3.2" => "clients",
        "1.3.6.1.5.5.7.3.3" => "code",
        "1.3.6.1.5.5.7.3.4" => "email",
        "1.3.6.1.5.5.7.3.8" => "time stamps",
        _ => use.FriendlyName ?? use.Value ?? "",
    };

    private static bool IsText(byte[] bytes) => bytes.AsSpan().IndexOfAnyExceptInRange((byte)9, (byte)126) < 0 || bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]);

    private static bool IsPfx(byte[] bytes)
    {
        try
        {
            return X509Certificate2.GetCertContentType(bytes) == X509ContentType.Pfx;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static TextResult Problem(string message) => new("") { Problem = new(message, 0) { IsAboutAll = true } };
}
