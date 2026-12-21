namespace Kitbelt.Core;

/// <summary>
/// The names that WinUI has for one and the same brush. The background of a button, for example, is another
/// name for that of all controls, and a new color has to go to each of them.
/// </summary>
/// <remarks>
/// It is a list, because looking them up in the running app makes WinUI mix up light and dark. It belongs to
/// one version of WinUI. A name that is missing keeps the color of Windows.
/// </remarks>
public static class BrushNames
{
    private static readonly Dictionary<string, string[]> Others = Read();

    /// <summary>The brush itself and its other names.</summary>
    public static IEnumerable<string> Of(string brush) => Others.GetValueOrDefault(brush, []).Prepend(brush);

    private static Dictionary<string, string[]> Read()
    {
        using var file = new StreamReader(typeof(BrushNames).Assembly.GetManifestResourceStream("BrushNames.txt")!);

        return file.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(": "))
            .ToDictionary(line => line[0], line => line[1].Split(' '));
    }
}
