using System.Security.Cryptography;

namespace Kitbelt.Tools.Hashes;

/// <param name="Name">Such as SHA-256.</param>
internal sealed record Digest(string Name, byte[] Bytes);

/// <summary>Works out many hashes of the same bytes at once, so a file is read only one time.</summary>
internal static class Digests
{
    public const string Crc = "CRC-32";

    // One processor stays free, so the PC doesn't get slow meanwhile.
    private static readonly ParallelOptions Sharing =
        new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };

    /// <summary>All of them, in the order they are shown.</summary>
    public static IReadOnlyList<string> Names { get; } =
        ["MD5", "SHA-1", "SHA-256", "SHA-384", "SHA-512", "SHA3-256", "SHA3-512", Crc];

    /// <summary>Whether Windows can work it out. SHA-3 needs Windows 11 24H2 or later.</summary>
    public static bool IsSupported(string name) => name switch
    {
        "SHA3-256" => SHA3_256.IsSupported,
        "SHA3-512" => SHA3_512.IsSupported,
        _ => true,
    };

    /// <param name="names">The hashes wanted. Unsupported ones are left out.</param>
    /// <param name="key">With a key, they are HMACs, which only the owner of the key can make. CRC-32 has none.</param>
    /// <param name="size">How many bytes there were. A pipe only tells at its end.</param>
    public static List<Digest> Of(Stream data, IEnumerable<string> names, byte[]? key, out long size)
    {
        size = 0;

        var wanted = names.Where(IsSupported).Where(name => key is null || name != Crc).ToList();
        var hashes = wanted.Where(name => name != Crc)
            .Select(name => (Name: name, Hash: key is null
                ? IncrementalHash.CreateHash(Algorithm(name))
                : IncrementalHash.CreateHMAC(Algorithm(name), key)))
            .ToList();
        var crc = wanted.Contains(Crc) ? new Crc32() : null;
        var buffer = new byte[1 << 20];
        int read;

        try
        {
            while ((read = data.Read(buffer)) > 0)
            {
                // Each hash has its own work, so for a large file they share the processors.
                var length = read;
                size += length;
                var work = hashes.Select(hash => (Action)(() => hash.Hash.AppendData(buffer, 0, length)))
                    .Append(() => crc?.Append(buffer.AsSpan(0, length)));

                if (length == buffer.Length)
                {
                    Parallel.ForEach(work, Sharing, append => append());
                }
                else
                {
                    foreach (var append in work)
                    {
                        append();
                    }
                }
            }

            return
            [
                .. wanted.Select(name => new Digest(
                    key is null ? name : "HMAC-" + name,
                    name == Crc ? crc!.Result() : hashes.First(hash => hash.Name == name).Hash.GetHashAndReset())),
            ];
        }
        finally
        {
            hashes.ForEach(hash => hash.Hash.Dispose());
        }
    }

    private static HashAlgorithmName Algorithm(string name) => name switch
    {
        "MD5" => HashAlgorithmName.MD5,
        "SHA-1" => HashAlgorithmName.SHA1,
        "SHA-256" => HashAlgorithmName.SHA256,
        "SHA-384" => HashAlgorithmName.SHA384,
        "SHA-512" => HashAlgorithmName.SHA512,
        "SHA3-256" => HashAlgorithmName.SHA3_256,
        "SHA3-512" => HashAlgorithmName.SHA3_512,
        _ => throw new ArgumentException($"No hash is called {name}.", nameof(name)),
    };
}
