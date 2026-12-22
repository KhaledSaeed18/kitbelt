using System.Globalization;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Dates;

/// <summary>A time zone and what to call it.</summary>
internal sealed partial record Zone(string Name, TimeZoneInfo Info)
{
    // Only those that mean the same everywhere in dates from programs. IST, for example, has three meanings.
    private static readonly Dictionary<string, int> Letters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EST"] = -5, ["EDT"] = -4, ["CST"] = -6, ["CDT"] = -5, ["MST"] = -7, ["MDT"] = -6, ["PST"] = -8, ["PDT"] = -7,
        ["HST"] = -10, ["JST"] = 9,
        ["WET"] = 0, ["WEST"] = 1, ["CET"] = 1, ["CEST"] = 2, ["EET"] = 2, ["EEST"] = 3,
    };

    /// <summary>Finds a zone by a city, a name such as America/New_York or Eastern Time, letters or an offset.</summary>
    public static Zone? Find(string text)
    {
        var name = text.Trim();

        if (name.ToUpperInvariant() is "Z" or "UTC" or "GMT")
        {
            return new Zone("UTC", TimeZoneInfo.Utc);
        }

        if (FromOffset(name) is { } offset)
        {
            return offset;
        }

        if (Letters.TryGetValue(name, out var hours))
        {
            return Fixed(name.ToUpperInvariant(), TimeSpan.FromHours(hours));
        }

        return IsName().IsMatch(name) ? FromName(name) : null;
    }

    private static Zone? FromOffset(string text)
    {
        if (Offset().Match(text) is not { Success: true } parts)
        {
            return null;
        }

        var hours = int.Parse(parts.Groups["hours"].ValueSpan, CultureInfo.InvariantCulture);
        var minutes = parts.Groups["minutes"] is { Success: true } group
            ? int.Parse(group.ValueSpan, CultureInfo.InvariantCulture)
            : 0;
        var length = new TimeSpan(hours, minutes, 0);

        if (minutes > 59 || length > TimeSpan.FromHours(14))
        {
            return null;
        }

        var sign = parts.Groups["sign"].Value == "+" ? '+' : '-';
        return Fixed($"{sign}{hours:00}:{minutes:00}", sign == '+' ? length : -length);
    }

    private static Zone Fixed(string name, TimeSpan offset) =>
        new(name, TimeZoneInfo.CreateCustomTimeZone($"Kitbelt {name}", offset, name, name));

    private static Zone? FromName(string name)
    {
        foreach (var id in ZoneNames.Find(name))
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return new Zone(ZoneNames.CityOf(id), zone);
            }
        }

        if (ZoneNames.FindCountry(name) is { } country)
        {
            return new Zone(country.Name, country.Zone);
        }

        // Windows lists some more cities, such as "(UTC+05:30) Chennai, Kolkata, Mumbai, New Delhi". Pacific
        // Time is there several times, and the one that most people mean is called "(US & Canada)".
        return TimeZoneInfo.GetSystemTimeZones()
            .OrderByDescending(zone => zone.DisplayName.EndsWith("(US & Canada)", StringComparison.Ordinal))
            .SelectMany(zone => NamesIn(zone.DisplayName), (zone, city) => new Zone(city, zone))
            .FirstOrDefault(zone => zone.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> NamesIn(string displayName) =>
        displayName[(displayName.IndexOf(')') + 1)..].Split(',').Select(city => city.Split('(')[0].Trim());

    [GeneratedRegex(@"^(UTC|GMT)?\s?(?<sign>[-+\u2212])(?<hours>[0-9]{1,2})(:?(?<minutes>[0-9]{2}))?\z", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();

    [GeneratedRegex(@"^[\p{L}][\p{L}\p{M}0-9 ._/+'-]*\z")]
    private static partial Regex IsName();
}
