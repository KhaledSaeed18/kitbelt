using System.Buffers.Text;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Jwt;

/// <summary>Why a text isn't a token.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class TokenMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <summary>A JSON web token, taken apart but not checked.</summary>
/// <param name="Payload">Null when it is encrypted.</param>
/// <param name="Signed">The part of the token that the signature is for.</param>
internal sealed partial record Token(JsonItem Header, JsonItem? Payload, byte[] Signed, byte[] Signature)
{
    private const int SignedParts = 3;
    private const int EncryptedParts = 5;

    /// <summary>How it is signed, such as HS256.</summary>
    public string Algorithm => Header.Find("alg") is { Kind: JsonKind.Text } name ? name.Text : "";

    /// <exception cref="TokenMistake">The text isn't a token.</exception>
    public static Token Read(string text)
    {
        // Mails and terminals break long lines, so the spaces go, but every letter remembers its place.
        var start = Before().Match(text).Length;
        var end = text.AsSpan().TrimEnd(" \t\r\n\"'`,;").Length;
        var places = Enumerable.Range(start, Math.Max(0, end - start)).Where(at => !char.IsWhiteSpace(text[at])).ToArray();
        var token = string.Concat(places.Select(at => text[at]));
        var parts = token.Split('.');

        if (parts.Length is not (SignedParts or EncryptedParts))
        {
            throw new TokenMistake(
                parts.Length == 1
                    ? "This isn't a JWT. One has three parts with dots between them."
                    : $"A JWT has three parts with dots between them, and this has {parts.Length}.",
                start);
        }

        var starts = new int[parts.Length];

        for (var part = 1; part < parts.Length; part++)
        {
            starts[part] = starts[part - 1] + parts[part - 1].Length + 1;
        }

        byte[] Bytes(int part) => Decode(parts[part], at => PlaceOf(starts[part] + at));

        int PlaceOf(int at) => at < places.Length ? places[at] : text.Length;

        JsonItem Object(int part, string name)
        {
            try
            {
                var item = JsonSource.Read(Encoding.UTF8.GetString(Bytes(part))).Root;

                if (item.Kind == JsonKind.Object)
                {
                    return item;
                }
            }
            catch (JsonMistake)
            {
                // Its place would be one inside of the part, which nobody can see.
            }

            throw new TokenMistake($"The {name} doesn't hold a JSON object. Part of the token may be missing.", PlaceOf(starts[part]));
        }

        var header = Object(0, "header");

        return parts.Length == EncryptedParts
            ? new Token(header, null, [], [])
            : new Token(
                header,
                Object(1, "payload"),
                Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
                Bytes(2));
    }

    private static byte[] Decode(string part, Func<int, int> placeOf)
    {
        // Some programs write the = at the end, which tokens leave out.
        var text = part.TrimEnd('=');
        var wrong = text.AsSpan().IndexOfAnyExcept(Letters);

        if (wrong >= 0)
        {
            throw new TokenMistake($"A token can't contain {text[wrong]}.", placeOf(wrong));
        }

        try
        {
            return Base64Url.DecodeFromChars(text);
        }
        catch (FormatException)
        {
            throw new TokenMistake("The end of this part is missing or was changed.", placeOf(0));
        }
    }

    private static readonly System.Buffers.SearchValues<char> Letters =
        System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    /// <summary>A token is often copied with the header of a request, or with quotes.</summary>
    [GeneratedRegex(@"^\s*(authorization\s*:)?\s*[""'`]?(bearer\s)?\s*[""'`]?", RegexOptions.IgnoreCase)]
    private static partial Regex Before();
}
