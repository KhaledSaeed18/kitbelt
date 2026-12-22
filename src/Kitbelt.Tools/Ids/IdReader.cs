using System.Buffers.Binary;
using System.Globalization;
using Kitbelt.Tools.Dates;

namespace Kitbelt.Tools.Ids;

/// <summary>Says what a UUID or a ULID is, and when it was made if it knows.</summary>
internal static class IdReader
{
    // From the start of the calendar that version 1 counts in, 15 October 1582, to 1970, in 100 ns.
    private const long GregorianTo1970 = 0x01B21DD213814000;

    /// <summary>Takes an id out of what is around it, such as quotes, braces or urn:uuid:.</summary>
    /// <returns>Its 16 bytes, and whether it is written as a ULID. Null when it is neither.</returns>
    public static (byte[] Bytes, bool IsUlid)? Read(string text)
    {
        var id = text.Trim().TrimEnd(',', ';').Trim('"', '\'', '`');

        if (id.StartsWith("urn:uuid:", StringComparison.OrdinalIgnoreCase))
        {
            id = id[9..];
        }

        if (Ulid.Read(id) is { } bytes)
        {
            return (bytes, true);
        }

        // .NET would read 0x0e8400-... and +50e8400-... too, but those are typing mistakes.
        if (!id.All(letter => char.IsAsciiHexDigit(letter) || letter is '-' or '{' or '}' or '(' or ')'))
        {
            return null;
        }

        foreach (var format in (string[])["D", "N", "B", "P"])
        {
            if (Guid.TryParseExact(id, format, out var guid))
            {
                return (guid.ToByteArray(bigEndian: true), false);
            }
        }

        return null;
    }

    /// <summary>A few lines about the id: what it is, when it was made, and how it looks as the other kind.</summary>
    public static string Describe(byte[] bytes, bool isUlid, Moment now, TimeZoneInfo local)
    {
        var uuid = new Guid(bytes, bigEndian: true).ToString();
        var ulid = Ulid.Write(bytes);
        var lines = new List<string> { isUlid ? ulid : uuid };

        if (isUlid)
        {
            lines.Add("ULID, sorted by time");
            lines.Add(Made(Moment.FromNanoseconds(Ulid.TimeOf(bytes) * 1_000_000m), now, local));
            lines.Add($"As a UUID: {uuid}");
            return string.Join('\n', lines);
        }

        var version = bytes[6] >> 4;
        var variant = bytes[8] >> 5;

        if (bytes.All(value => value == 0))
        {
            lines.Add("The nil UUID, all zeros. It stands for no id");
        }
        else if (bytes.All(value => value == 0xFF))
        {
            lines.Add("The max UUID, all ones");
        }
        else if (variant >> 1 != 0b10)
        {
            lines.Add(variant == 0b110
                ? "Not a standard UUID: an old kind of Microsoft GUID"
                : "Not a standard UUID: its variant bits are of another kind");
        }
        else
        {
            lines.Add($"UUID version {version}, {Kind(version)}");

            if (TimeOf(bytes, version) is { } made)
            {
                lines.Add(Made(made, now, local));
            }

            // Only these start with milliseconds since 1970, so only they say the same as a ULID.
            if (version == 7)
            {
                lines.Add($"As a ULID: {ulid}");
            }
        }

        return string.Join('\n', lines);
    }

    private static string Kind(int version) => version switch
    {
        1 => "with the time and the network card of the PC that made it",
        2 => "for DCE security, which is rarely used",
        3 => "an MD5 hash of a name",
        4 => "random",
        5 => "a SHA-1 hash of a name",
        6 => "version 1 in another order, sorted by time",
        7 => "sorted by time",
        8 => "made in a way of its own",
        _ => "which doesn't exist",
    };

    private static Moment? TimeOf(byte[] bytes, int version)
    {
        var high = BinaryPrimitives.ReadInt64BigEndian(bytes);

        long? ticks = version switch
        {
            // time_low, time_mid and time_hi without the version, in this order in the bytes.
            1 => ((high & 0x0FFF) << 48) | (((high >>> 16) & 0xFFFF) << 32) | (high >>> 32),
            // The same 60 bits from the highest to the lowest.
            6 => ((high >>> 4) & ~0xFFFL) | (high & 0x0FFF),
            _ => null,
        };

        return version == 7
            ? Moment.FromNanoseconds(Ulid.TimeOf(bytes) * 1_000_000m)
            : ticks is { } count ? Moment.FromNanoseconds((count - GregorianTo1970) * 100m) : null;
    }

    private static string Made(Moment made, Moment now, TimeZoneInfo local)
    {
        if (!made.IsInRange)
        {
            return "Made at a time that doesn't exist";
        }

        var date = made.In(local).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var milliseconds = (made.Nanoseconds / 1_000_000).ToString("000", CultureInfo.InvariantCulture);

        return $"Made {date}.{milliseconds}, {made.From(now)}";
    }
}
