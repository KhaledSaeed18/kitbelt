using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Kitbelt.Tools.Emoji;

/// <param name="Text">What is copied. For some emoji it ends with a sign that asks for the colored form.</param>
/// <param name="Name">What Unicode calls it, in small letters.</param>
internal sealed record Character(int Code, string Text, string Name, bool IsEmoji);

/// <summary>Emoji and symbols with their names, from the part of Windows that knows all of Unicode.</summary>
internal static class Characters
{
    private const int IsEmoji = 57;
    private const int IsShownAsEmoji = 58;
    private const int IsSkinTone = 59;
    private const int IsPicture = 64;

    // Punctuation, currencies, arrows, math, technical signs, boxes, shapes, and the letters of Greek.
    private static readonly (int First, int Last)[] Symbols =
    [
        (0xA1, 0xBF), (0xD7, 0xD7), (0xF7, 0xF7), (0x391, 0x3C9), (0x2010, 0x205E), (0x2070, 0x209C), (0x20A0, 0x20C0), (0x2100, 0x214F),
        (0x2150, 0x218B), (0x2190, 0x21FF), (0x2200, 0x22FF), (0x2300, 0x23FF), (0x2460, 0x24FF), (0x2500, 0x25FF), (0x2600, 0x27BF),
        (0x27F0, 0x27FF), (0x2900, 0x297F), (0x2B00, 0x2BFF),
    ];

    private static readonly Lazy<IReadOnlyList<Character>> Known = new(Read);

    /// <summary>The emoji first. Empty when Windows is too old to know them.</summary>
    public static IReadOnlyList<Character> All => Known.Value;

    private static IReadOnlyList<Character> Read()
    {
        try
        {
            var emoji = Enumerable.Range(0x2300, 0x1FAFF - 0x2300 + 1)
                .Where(IsColored)
                .Select(code => Make(code, isEmoji: true));
            var symbols = Symbols.SelectMany(range => Enumerable.Range(range.First, range.Last - range.First + 1))
                .Where(code => !IsColored(code))
                .Select(code => Make(code, isEmoji: false));

            return [.. emoji.Concat(symbols).OfType<Character>()];
        }
        catch (Exception problem) when (problem is DllNotFoundException or EntryPointNotFoundException)
        {
            return [];
        }
    }

    /// <summary>
    /// Whether people mean the picture. Unicode counts signs such as the one for copyright and some arrows as emoji too, but shows them
    /// as letters unless it is asked for the picture.
    /// </summary>
    private static bool IsColored(int code) =>
        Has(code, IsPicture) && Has(code, IsEmoji) && !Has(code, IsSkinTone) && (Has(code, IsShownAsEmoji) || code >= 0x2600);

    private static Character? Make(int code, bool isEmoji)
    {
        // It can have been left free, or be a sign that nobody sees.
        if (Rune.GetUnicodeCategory(new Rune(code)) is UnicodeCategory.OtherNotAssigned or UnicodeCategory.Format or UnicodeCategory.SpaceSeparator
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Control)
        {
            return null;
        }

        var name = new byte[128];
        var length = GetName(code, 0, name, name.Length, out var problem);

        return problem > 0 || length <= 0 ? null : new(
            code,
            char.ConvertFromUtf32(code) + (isEmoji && !Has(code, IsShownAsEmoji) ? "\uFE0F" : ""),
            Encoding.ASCII.GetString(name, 0, length).ToLowerInvariant(),
            isEmoji);
    }

    private static bool Has(int code, int property) => HasProperty(code, property) != 0;

    [DllImport("icu.dll", EntryPoint = "u_charName")]
    private static extern int GetName(int code, int choice, [Out] byte[] name, int room, out int problem);

    [DllImport("icu.dll", EntryPoint = "u_hasBinaryProperty")]
    private static extern sbyte HasProperty(int code, int property);
}
