using System.Buffers.Text;
using System.Globalization;
using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.Base64;

/// <summary>Turns text into Base64 and back, packed with GZip or not. It sees by itself which way to go.</summary>
public static class Base64TextTool
{
    private const string Way = "way";
    private const string ByItself = "Decide by itself";
    private const string Encode = "Encode";
    private const string Decode = "Decode";

    private const string Alphabet = "alphabet";
    private const string Standard = "Standard, with + and /";
    private const string ForAddresses = "For web addresses, with - and _";

    private const string Packing = "packing";
    private const string NotPacked = "Don't pack";
    private const string Packed = "Pack before encoding";

    // Below these sizes a word can be Base64 by chance: 12 letters give 9 bytes, 16 give 12.
    private const int ShortBytes = 9;
    private const int SureBytes = 12;

    public static TextTool Tool { get; } = new()
    {
        Id = "base64-text",
        Command = "base64",
        Name = "Base64 text",
        Description = "Encode and decode Base64 and GZip",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uE8C1",
        OtherWords = ["b64", "gzip", "compress text", "decode base64"],
        InputHint = "Paste or type text or Base64",
        Fits = LooksEncoded,
        Options =
        [
            new(Way, "Direction", ByItself, Encode, Decode),
            new(Alphabet, "Letters for encoding", Standard, ForAddresses),
            new(Packing, "GZip", NotPacked, Packed),
        ],
        Run = Run,
    };

    private static bool LooksEncoded(string text)
    {
        try
        {
            return Decoded(text, sure: false) is not null;
        }
        catch (Base64Mistake)
        {
            // A picture, or GZip that is broken. The page says so.
            return true;
        }
    }

    private static TextResult Run(TextInput input)
    {
        // Spaces alone can be encoded, but only for someone who asks for it.
        if (input.Text.Length == 0 || (string.IsNullOrWhiteSpace(input.Text) && input.Options[Way] != Encode))
        {
            return TextResult.Empty;
        }

        try
        {
            return input.Options[Way] switch
            {
                Encode => Encoded(input),
                Decode => Decoded(input.Text, sure: true)!,
                _ => Decoded(input.Text, sure: false) ?? Encoded(input),
            };
        }
        catch (Base64Mistake mistake)
        {
            return new TextResult("")
            {
                Problem = new(mistake.Message, mistake.Position ?? 0) { IsAboutAll = mistake.Position is null },
            };
        }
    }

    private static TextResult Encoded(TextInput input)
    {
        var bytes = Encoding.UTF8.GetBytes(input.Text);
        var packed = input.Options[Packing] == Packed;

        if (packed)
        {
            bytes = GZip.Pack(bytes);
        }

        // An = would have to be written as %3D in a web address, and it isn't needed to decode.
        var text = input.Options[Alphabet] == ForAddresses
            ? Base64Url.EncodeToString(bytes)
            : Convert.ToBase64String(bytes);

        return new TextResult(text) { Note = packed ? "Packed, then encoded" : "Encoded" };
    }

    /// <param name="sure">
    /// Whether the user said it is Base64. Without that, a text that isn't clearly Base64 of a text is
    /// taken as the text to encode, and null comes back.
    /// </param>
    private static TextResult? Decoded(string text, bool sure)
    {
        Base64Bytes read;

        try
        {
            read = Base64Reader.Read(text);
        }
        catch (Base64Mistake) when (!sure)
        {
            return null;
        }

        // Words with spaces between them are made of Base64 letters too, and so are short ones.
        if (!sure && (!read.IsExact || read.HasSpaces || read.Bytes.Length < ShortBytes && !read.IsMarked))
        {
            return null;
        }

        var bytes = read.Bytes;
        var packed = GZip.IsPacked(bytes);

        if (packed)
        {
            bytes = GZip.Unpack(bytes);
        }

        if (TextBytes.Read(bytes) is not { } decoded)
        {
            var kind = TextBytes.KindOf(bytes);

            // A picture is clearly Base64, so encoding its letters again would help nobody.
            return sure || packed || kind is not null
                ? throw new Base64Mistake(
                    kind is not null
                        ? $"This is {kind}, not text."
                        : string.Create(CultureInfo.InvariantCulture, $"This is {bytes.Length:N0} bytes of something other than text."))
                : null;
        }

        // Short random letters can decode to a few odd characters, such as V҇ or 갬.
        if (!sure && !packed && bytes.Length < SureBytes && !Ascii.IsValid(decoded.Text))
        {
            return null;
        }

        return new TextResult(decoded.Text)
        {
            Note = packed ? "Decoded and unpacked" : decoded.IsUtf16 ? "Decoded, UTF-16 text" : "Decoded",
        };
    }
}
