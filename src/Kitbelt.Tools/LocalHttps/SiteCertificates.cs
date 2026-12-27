using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Kitbelt.Tools.LocalHttps;

/// <summary>
/// Makes a certificate for one name and lets Windows trust it, for this user only. There is no authority that could sign
/// others, so nobody could do anything with a stolen key but pretend to be that one test name.
/// </summary>
internal static class SiteCertificates
{
    // How its entry shows in the certificates of Windows.
    private const string Label = "Kitbelt: ";

    // Browsers don't take much longer ones.
    private static readonly TimeSpan Validity = TimeSpan.FromDays(397);

    private static readonly TimeSpan RenewBefore = TimeSpan.FromDays(7);

    /// <returns>One that is still good for a while and trusted, or null.</returns>
    public static X509Certificate2? Find(string name)
    {
        using var own = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        using var trusted = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        own.Open(OpenFlags.ReadOnly);
        trusted.Open(OpenFlags.ReadOnly);

        return Of(own, name)
            .Where(certificate => certificate.HasPrivateKey
                && certificate.NotAfter - DateTime.Now > RenewBefore
                && trusted.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, validOnly: false).Count > 0)
            .MaxBy(certificate => certificate.NotAfter);
    }

    /// <summary>Windows shows the certificate and asks the user.</summary>
    /// <returns>Why there is none, or null.</returns>
    public static string? Make(string name)
    {
        Remove(name);

        using var certificate = Create(name, DateTimeOffset.UtcNow);

        // The key stays in the store of Windows and can't be taken out again.
        using var kept = X509CertificateLoader.LoadPkcs12(
            certificate.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet);
        kept.FriendlyName = Label + name;

        using var own = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        using var trusted = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        own.Open(OpenFlags.ReadWrite);
        trusted.Open(OpenFlags.ReadWrite);
        own.Add(kept);

        try
        {
            using var open = X509CertificateLoader.LoadCertificate(kept.RawData);
            open.FriendlyName = Label + name;
            trusted.Add(open);
            return null;
        }
        catch (CryptographicException)
        {
            Remove(name);
            return "Browsers would show a warning, because Windows wasn't allowed to trust the certificate.";
        }
    }

    /// <summary>Takes out all that were made for the name, with their keys. Windows asks for those it trusts.</summary>
    public static void Remove(string name)
    {
        foreach (var place in (StoreName[])[StoreName.Root, StoreName.My])
        {
            using var store = new X509Store(place, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadWrite);

            foreach (var certificate in Of(store, name))
            {
                try
                {
                    store.Remove(certificate);

                    if (place == StoreName.My)
                    {
                        DeleteKey(certificate);
                    }
                }
                catch (CryptographicException)
                {
                    // The user said no. It stays, and is good for nothing but this name.
                }
            }
        }
    }

    internal static X509Certificate2 Create(string name, DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={name}, O=Kitbelt on this PC", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(name);

        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, pathLengthConstraint: 0, critical: true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: true));

        // A clock that is a little behind should still take it.
        return request.CreateSelfSigned(now.AddHours(-1), now + Validity);
    }

    /// <summary>Only those that were made here, so nothing else in the store is ever touched.</summary>
    private static X509Certificate2[] Of(X509Store store, string name) =>
        [.. store.Certificates.Where(certificate => certificate.Subject == $"CN={name}, O=Kitbelt on this PC" && certificate.Subject == certificate.Issuer)];

    private static void DeleteKey(X509Certificate2 certificate)
    {
        using var key = certificate.GetECDsaPrivateKey();

        if (key is ECDsaCng { Key: { IsEphemeral: false } kept })
        {
            kept.Delete();
        }
    }
}
