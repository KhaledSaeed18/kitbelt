using System.Runtime.InteropServices;

namespace Kitbelt.Tools.Dates;

/// <summary>
/// All names such as America/New_York. .NET only finds one that is spelled exactly right, and can't list
/// them, but the language library that is part of Windows can.
/// </summary>
internal static class ZoneNames
{
    private static readonly Lazy<string[]> Names = new(ReadAll);

    /// <summary>Those that match a whole name, and then those where only the city does, in any case.</summary>
    public static IEnumerable<string> Find(string text)
    {
        var name = Simplify(text);

        return Names.Value.Where(id => Simplify(id) == name)
            .Concat(Names.Value.Where(id => id.Contains('/') && Simplify(CityOf(id)) == name));
    }

    /// <summary>New York for America/New_York.</summary>
    public static string CityOf(string id) => id[(id.LastIndexOf('/') + 1)..].Replace('_', ' ');

    private static string Simplify(string name) => name.Replace('_', ' ').Replace('-', ' ').ToUpperInvariant();

    private static string[] ReadAll()
    {
        var error = 0;
        var list = OpenTimeZones(ref error);
        var names = new List<string>();

        while (list != 0 && Next(list, out var length, ref error) is var name and not 0)
        {
            names.Add(Marshal.PtrToStringUni(name, length));
        }

        if (list != 0)
        {
            Close(list);
        }

        // Names such as Etc/GMT+5 count backwards, and +5 is easier to type. Old names of three letters
        // surprise: BST is Bangladesh there, and AST is Alaska. Zone knows those that are clear.
        return [.. names.Where(id => !id.StartsWith("Etc/", StringComparison.Ordinal) && id.Length > 3)];
    }

    [DllImport("icu.dll", EntryPoint = "ucal_openTimeZones")]
    private static extern nint OpenTimeZones(ref int error);

    [DllImport("icu.dll", EntryPoint = "uenum_unext")]
    private static extern nint Next(nint list, out int length, ref int error);

    [DllImport("icu.dll", EntryPoint = "uenum_close")]
    private static extern void Close(nint list);
}
