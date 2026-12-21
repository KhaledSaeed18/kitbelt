using System.Text;

namespace Kitbelt.Tools.Url;

/// <summary>Writes text so that a web address can hold it, with %XX for every byte it can't.</summary>
internal static class UrlEncoder
{
    // What gives an address its shape. A value has to encode them, or they would change the address.
    private const string Shape = ":/?#[]@!$&'()*+,;=";

    /// <summary>Encodes one value, such as a search term, so that only letters, digits and - . _ ~ stay.</summary>
    /// <param name="plus">Whether a space becomes +, as forms send it, instead of %20.</param>
    public static string Value(string text, bool plus)
    {
        var encoded = new StringBuilder(text.Length * 3 / 2);

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == ' ' && plus)
            {
                encoded.Append('+');
            }
            else if (IsPlain(rune))
            {
                encoded.Append((char)rune.Value);
            }
            else
            {
                Escape(encoded, rune);
            }
        }

        return encoded.ToString();
    }

    /// <summary>
    /// Encodes a whole address, such as one with spaces or other letters in it. What gives it its shape
    /// stays, and so does what is encoded already.
    /// </summary>
    public static string Address(string text)
    {
        var encoded = new StringBuilder(text.Length * 3 / 2);
        var at = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            var isEncoded = rune.Value == '%' && IsEscape(text, at);

            if (IsPlain(rune) || isEncoded || rune.IsAscii && Shape.Contains((char)rune.Value, StringComparison.Ordinal))
            {
                encoded.Append((char)rune.Value);
            }
            else
            {
                Escape(encoded, rune);
            }

            at += rune.Utf16SequenceLength;
        }

        return encoded.ToString();
    }

    /// <summary>Whether a % at this place starts a byte, such as %2F.</summary>
    public static bool IsEscape(string text, int at) =>
        at + 2 < text.Length && text[at] == '%' && char.IsAsciiHexDigit(text[at + 1]) && char.IsAsciiHexDigit(text[at + 2]);

    private static bool IsPlain(Rune rune) =>
        rune.IsAscii && (char.IsAsciiLetterOrDigit((char)rune.Value) || rune.Value is '-' or '.' or '_' or '~');

    private static void Escape(StringBuilder encoded, Rune rune)
    {
        Span<byte> bytes = stackalloc byte[4];
        var length = rune.EncodeToUtf8(bytes);

        foreach (var value in bytes[..length])
        {
            encoded.Append('%').Append(value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
