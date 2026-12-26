using System.Buffers;

namespace Kitbelt.Tools.Texts;

/// <summary>The name of a saved text is the name of its file, so Windows has a say in it.</summary>
internal static class TextName
{
    public const int MaxLength = 80;

    private const int MaxFirstWords = 50;
    private const string Forbidden = "\\/:*?\"<>|";

    private static readonly SearchValues<char> ForbiddenLetters = SearchValues.Create(Forbidden);

    // Windows keeps these for devices, whatever comes after a dot.
    private static readonly string[] Devices =
        ["con", "prn", "aux", "nul", .. Enumerable.Range(1, 9).SelectMany(number => new[] { $"com{number}", $"lpt{number}" })];

    /// <summary>What is wrong with a name, or null when it can be used.</summary>
    public static string? Problem(string name)
    {
        if (name.AsSpan().IndexOfAny(ForbiddenLetters) is >= 0 and var at)
        {
            return $"A name can't have {name[at]} in it, because it is also the name of a file.";
        }

        if (name.Length > MaxLength)
        {
            return $"This name is too long. {MaxLength} letters fit.";
        }

        return name.Any(char.IsControl) || name.StartsWith('.') || name.EndsWith('.') || IsDevice(name)
            ? "Windows doesn't allow this name for a file. Try another one."
            : null;
    }

    /// <summary>Whether Windows keeps a name for a device, so that no file or folder can have it.</summary>
    public static bool IsDevice(string name) => Devices.Contains(name.Split('.')[0].Trim().ToLowerInvariant());

    /// <summary>The first words of a text, as far as they can be in a name.</summary>
    /// <param name="fallback">What to take when there are none.</param>
    public static string From(string text, string fallback)
    {
        var line = text.Split('\n').Select(Clean).FirstOrDefault(line => line.Length > 0) ?? "";

        if (line.Length > MaxFirstWords)
        {
            var end = line.LastIndexOf(' ', MaxFirstWords);
            line = line[..(end > 0 ? end : char.IsHighSurrogate(line[MaxFirstWords - 1]) ? MaxFirstWords - 1 : MaxFirstWords)];
        }

        line = line.TrimEnd('.', ' ', ',', ';');
        return line.Length > 0 && Problem(line) is null ? line : fallback;
    }

    /// <summary>Also without what starts a heading or a list in Markdown.</summary>
    private static string Clean(string line) =>
        string.Join(' ', string.Concat(line.Select(letter => char.IsControl(letter) || Forbidden.Contains(letter) ? ' ' : letter))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimStart('#', '-', '.', ' ');
}
