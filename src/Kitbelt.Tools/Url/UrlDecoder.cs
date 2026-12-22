using System.Text;

namespace Kitbelt.Tools.Url;

/// <summary>Why a text can't be decoded.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class UrlMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <param name="IsLatin1">Whether the bytes weren't UTF-8, as on older pages, and were read as Latin-1.</param>
internal sealed record DecodedUrl(string Text, bool IsLatin1);

/// <summary>Turns %XX back into what it stands for.</summary>
internal static class UrlDecoder
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);

    /// <summary>Whether the text holds at least one %XX, and no % that isn't one.</summary>
    public static bool LooksEncoded(string text)
    {
        var found = false;

        for (var at = text.IndexOf('%'); at >= 0; at = text.IndexOf('%', at + 1))
        {
            if (!UrlEncoder.IsEscape(text, at))
            {
                return false;
            }

            found = true;
        }

        return found;
    }

    /// <exception cref="UrlMistake">A % isn't followed by two hex digits.</exception>
    public static DecodedUrl Decode(string text)
    {
        var bytes = new List<byte>(text.Length);
        var spaces = PlusIsSpaceFrom(text);
        Span<byte> buffer = stackalloc byte[4];

        for (var at = 0; at < text.Length;)
        {
            if (text[at] == '%')
            {
                if (!UrlEncoder.IsEscape(text, at))
                {
                    throw new UrlMistake("A % needs two of 0-9 and A-F after it. On its own, it is written as %25.", at);
                }

                bytes.Add(Convert.ToByte(text.Substring(at + 1, 2), 16));
                at += 3;
            }
            else if (text[at] == '+' && at >= spaces)
            {
                bytes.Add((byte)' ');
                at++;
            }
            else
            {
                Rune.DecodeFromUtf16(text.AsSpan(at), out var rune, out var length);
                bytes.AddRange(buffer[..rune.EncodeToUtf8(buffer)]);
                at += length;
            }
        }

        try
        {
            return new DecodedUrl(Utf8.GetString([.. bytes]), false);
        }
        catch (DecoderFallbackException)
        {
            return new DecodedUrl(AsLatin1(text, spaces), true);
        }
    }

    /// <summary>
    /// Forms send a space as +, but in the path of an address a + is a +, as in /c++/. So + counts as a
    /// space from the ? of an address on, and everywhere in a text that isn't an address.
    /// </summary>
    private static int PlusIsSpaceFrom(string text)
    {
        // An address for mail or a phone number has no forms, and people do have a + in both.
        if (text.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            return text.Length;
        }

        var isAddress = text.Contains("://", StringComparison.Ordinal) || text.StartsWith('/');

        if (!isAddress)
        {
            return 0;
        }

        var query = text.IndexOfAny(['?', '#']);

        return query >= 0 ? query : text.Length;
    }

    private static string AsLatin1(string text, int spaces)
    {
        var decoded = new StringBuilder(text.Length);

        for (var at = 0; at < text.Length; at++)
        {
            if (UrlEncoder.IsEscape(text, at))
            {
                decoded.Append((char)Convert.ToByte(text.Substring(at + 1, 2), 16));
                at += 2;
            }
            else
            {
                decoded.Append(text[at] == '+' && at >= spaces ? ' ' : text[at]);
            }
        }

        return decoded.ToString();
    }
}
