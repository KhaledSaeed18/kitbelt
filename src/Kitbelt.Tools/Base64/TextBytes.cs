using System.Text;

namespace Kitbelt.Tools.Base64;

/// <param name="IsUtf16">Whether it was written with two bytes for each letter, as Windows does in places.</param>
public sealed record ReadText(string Text, bool IsUtf16);

/// <summary>Tells text from other bytes, such as a picture.</summary>
public static class TextBytes
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    private static readonly Encoding Utf16 = new UnicodeEncoding(false, false, throwOnInvalidBytes: true);
    private static readonly Encoding Utf16BigEndian = new UnicodeEncoding(true, false, throwOnInvalidBytes: true);

    /// <returns>Null when the bytes aren't text.</returns>
    public static ReadText? Read(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;

        if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return Try(Utf8, span[3..], false);
        }

        if (span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Try(Utf16, span[2..], true);
        }

        if (span.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Try(Utf16BigEndian, span[2..], true);
        }

        // PowerShell's -EncodedCommand is such a text without a mark at the start. Without the mark,
        // any even number of bytes reads as some Chinese, so it has to be in Latin letters.
        return Try(Utf8, span, false)
            ?? (span.Length >= 2 && IsLatinUtf16(span) ? Try(Utf16, span, true) : null);
    }

    private static bool IsLatinUtf16(ReadOnlySpan<byte> bytes)
    {
        for (var at = 1; at < bytes.Length; at += 2)
        {
            if (bytes[at] != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What kind of file the bytes are, such as "a PNG image", when it is a common one.</summary>
    public static string? KindOf(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;

        return span switch
        {
            [0x89, (byte)'P', (byte)'N', (byte)'G', ..] => "a PNG image",
            [0xFF, 0xD8, 0xFF, ..] => "a JPEG image",
            [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => "a GIF image",
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => "a WebP image",
            [(byte)'%', (byte)'P', (byte)'D', (byte)'F', ..] => "a PDF file",
            [(byte)'P', (byte)'K', 3, 4, ..] => "a ZIP file, or an Office file",
            [0x30, 0x82, ..] => "a certificate or a key",
            _ => null,
        };
    }

    private static ReadText? Try(Encoding encoding, ReadOnlySpan<byte> bytes, bool isUtf16)
    {
        if (isUtf16 && bytes.Length % 2 != 0)
        {
            return null;
        }

        try
        {
            var text = encoding.GetString(bytes);

            return IsReadable(text) ? new ReadText(text, isUtf16) : null;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>
    /// Text has no invisible characters, apart from tabs, line breaks and the colors of a terminal, such as ESC[31m.
    /// </summary>
    private static bool IsReadable(string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            var isColor = text[at] == '\e' && at + 1 < text.Length && text[at + 1] == '[';

            if (char.IsControl(text[at]) && text[at] is not ('\t' or '\n' or '\r') && !isColor)
            {
                return false;
            }
        }

        return true;
    }
}
