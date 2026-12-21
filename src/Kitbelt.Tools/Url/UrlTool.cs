using Kitbelt.Core;

namespace Kitbelt.Tools.Url;

/// <summary>Encodes text for web addresses, and decodes it again. It sees by itself which way to go.</summary>
public static class UrlTool
{
    private const string Way = "way";
    private const string ByItself = "Decide by itself";
    private const string Encode = "Encode";
    private const string Decode = "Decode";

    private const string Part = "part";
    private const string Value = "One value, such as a search term";
    private const string Address = "A whole web address";

    private const string Spaces = "spaces";
    private const string Percent = "%20";
    private const string Plus = "+, as forms send them";

    public static TextTool Tool { get; } = new()
    {
        Id = "url-encoding",
        Command = "url",
        Name = "URL encoding",
        Description = "Encode and decode text for web addresses",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uE71B",
        OtherWords = ["percent encoding", "urlencode", "urldecode", "escape url", "encode uri"],
        InputHint = "Paste or type text, or an encoded address",
        Fits = UrlDecoder.LooksEncoded,
        Options =
        [
            new(Way, "Direction", ByItself, Encode, Decode),
            new(Part, "Encode it as", Value, Address),
            new(Spaces, "Spaces in a value become", Percent, Plus),
        ],
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (input.Text.Length == 0)
        {
            return TextResult.Empty;
        }

        var way = input.Options[Way];

        if (way == Encode || (way == ByItself && !UrlDecoder.LooksEncoded(input.Text)))
        {
            return new TextResult(input.Options[Part] == Address
                ? UrlEncoder.Address(input.Text)
                : UrlEncoder.Value(input.Text, plus: input.Options[Spaces] == Plus))
            {
                Note = "Encoded",
            };
        }

        try
        {
            var decoded = UrlDecoder.Decode(input.Text);

            return new TextResult(decoded.Text) { Note = decoded.IsLatin1 ? "Decoded, as Latin-1" : "Decoded" };
        }
        catch (UrlMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position) };
        }
    }
}
