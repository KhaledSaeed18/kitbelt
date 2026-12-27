using System.Runtime.InteropServices;

namespace Kitbelt.Tools.HostCheck;

/// <param name="Kind">Such as MX.</param>
/// <param name="Seconds">How long others may remember it.</param>
internal sealed record DnsRecord(string Kind, string Value, int Seconds);

/// <summary>Asks the DNS server of this PC. .NET can only ask for addresses.</summary>
internal static class DnsRecords
{
    private static readonly (ushort Type, string Kind)[] Kinds =
        [(1, "A"), (28, "AAAA"), (5, "CNAME"), (15, "MX"), (2, "NS"), (16, "TXT")];

    /// <summary>All kinds that people look for. Those that a host doesn't have are left out.</summary>
    public static IReadOnlyList<DnsRecord> Of(string host)
    {
        var found = new IReadOnlyList<DnsRecord>[Kinds.Length];
        Parallel.For(0, Kinds.Length, at => found[at] = Ask(host, Kinds[at].Type, Kinds[at].Kind));

        // An answer for an address also has the CNAME that leads to it.
        return [.. found.SelectMany(records => records).Distinct()];
    }

    private static List<DnsRecord> Ask(string host, ushort type, string kind)
    {
        // Not from the memory of Windows, because a change should show at once.
        const uint fresh = 0x8;
        const int freeAll = 1;
        var records = new List<DnsRecord>();

        if (DnsQuery_W(host, type, fresh, 0, out var first, 0) != 0)
        {
            return records;
        }

        try
        {
            // DNS_RECORD on 64-bit Windows: the next one, the name, the type, the length, flags, the time to live, and the data.
            for (var record = first; record != 0; record = Marshal.ReadIntPtr(record))
            {
                const int typeAt = 16;
                const int timeAt = 24;
                const int dataAt = 32;
                var data = record + dataAt;

                if ((ushort)Marshal.ReadInt16(record, typeAt) != type)
                {
                    continue;
                }

                var value = type switch
                {
                    1 => new System.Net.IPAddress(Bytes(data, 4)).ToString(),
                    28 => new System.Net.IPAddress(Bytes(data, 16)).ToString(),
                    15 => $"{Marshal.ReadInt16(data, 8)} {TextAt(data)}",
                    16 => string.Concat(Enumerable.Range(0, Marshal.ReadInt32(data)).Select(at => TextAt(data + 8 + at * 8))),
                    _ => TextAt(data),
                };

                records.Add(new(kind, value, Marshal.ReadInt32(record, timeAt)));
            }
        }
        finally
        {
            DnsFree(first, freeAll);
        }

        return records;
    }

    private static byte[] Bytes(nint from, int count)
    {
        var bytes = new byte[count];
        Marshal.Copy(from, bytes, 0, count);
        return bytes;
    }

    private static string TextAt(nint place) => Marshal.PtrToStringUni(Marshal.ReadIntPtr(place)) ?? "";

    [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)]
    private static extern int DnsQuery_W(string name, ushort type, uint options, nint extra, out nint records, nint reserved);

    [DllImport("dnsapi.dll")]
    private static extern void DnsFree(nint records, int how);
}
