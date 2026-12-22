using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Kitbelt.Tools.Dates;

/// <summary>
/// All names such as America/New_York. .NET only finds one that is spelled exactly right, and can't list
/// them, but the language library that is part of Windows can.
/// </summary>
internal static class ZoneNames
{
    private static readonly Lazy<(string Id, string Name, string? City)[]> Names = new(() =>
        [.. ReadAll().Select(id => (id, Simplify(id), id.Contains('/') ? Simplify(CityOf(id)) : null))]);

    private static readonly Lazy<Dictionary<string, RegionInfo>> Countries = new(() =>
        CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(culture => new RegionInfo(culture.Name))
            .DistinctBy(region => Simplify(region.EnglishName))
            .ToDictionary(region => Simplify(region.EnglishName)));

    /// <summary>Those that match a whole name, and then those where only the city does, in any case.</summary>
    public static IEnumerable<string> Find(string text)
    {
        var name = Simplify(text);

        return Names.Value.Where(zone => zone.Name == name)
            .Concat(Names.Value.Where(zone => zone.City == name))
            .Select(zone => zone.Id);
    }

    /// <summary>
    /// The zone of a country such as India, by its English name. Null when the clocks differ within the
    /// country, because one of its cities has to be named then.
    /// </summary>
    public static (string Name, TimeZoneInfo Zone)? FindCountry(string text)
    {
        // Other codes of two letters aren't read. AM would be Armenia, and AT Austria.
        var name = Simplify(text) is var typed && typed == "UK" ? "UNITED KINGDOM" : typed;

        if (!Countries.Value.TryGetValue(name, out var country))
        {
            return null;
        }

        var error = 0;
        const int places = 2;
        var zones = ReadAll(OpenTimeZonesIn(places, country.TwoLetterISORegionName, 0, ref error))
            .Select(id => TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null)
            .OfType<TimeZoneInfo>()
            .ToArray();

        return zones.Length > 0 && zones.All(zone => zone.HasSameRules(zones[0])) ? (country.EnglishName, zones[0]) : null;
    }

    /// <summary>New York for America/New_York.</summary>
    public static string CityOf(string id) => id[(id.LastIndexOf('/') + 1)..].Replace('_', ' ');

    /// <summary>Without accents, because the names have none: São Paulo is America/Sao_Paulo.</summary>
    private static string Simplify(string name) =>
        string.Concat(name.Normalize(NormalizationForm.FormD).Where(letter => char.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark))
            .Replace('_', ' ').Replace('-', ' ').ToUpperInvariant();

    private static string[] ReadAll()
    {
        var error = 0;

        // Names such as Etc/GMT+5 count backwards, and +5 is easier to type. Old names of three letters
        // surprise: BST is Bangladesh there, and AST is Alaska. Zone knows those that are clear.
        return [.. ReadAll(OpenTimeZones(ref error)).Where(id => !id.StartsWith("Etc/", StringComparison.Ordinal) && id.Length > 3)];
    }

    private static List<string> ReadAll(nint list)
    {
        var error = 0;
        var names = new List<string>();

        while (list != 0 && Next(list, out var length, ref error) is var name and not 0)
        {
            names.Add(Marshal.PtrToStringUni(name, length));
        }

        if (list != 0)
        {
            Close(list);
        }

        return names;
    }

    [DllImport("icu.dll", EntryPoint = "ucal_openTimeZones")]
    private static extern nint OpenTimeZones(ref int error);

    [DllImport("icu.dll", EntryPoint = "ucal_openTimeZoneIDEnumeration")]
    private static extern nint OpenTimeZonesIn(int kind, [MarshalAs(UnmanagedType.LPStr)] string country, nint offset, ref int error);

    [DllImport("icu.dll", EntryPoint = "uenum_unext")]
    private static extern nint Next(nint list, out int length, ref int error);

    [DllImport("icu.dll", EntryPoint = "uenum_close")]
    private static extern void Close(nint list);
}
