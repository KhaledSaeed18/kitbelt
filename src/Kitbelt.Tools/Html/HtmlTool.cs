using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Html;

/// <summary>Writes text so that HTML shows it as it is, and turns it back. It sees by itself which way to go.</summary>
public static partial class HtmlTool
{
    private const string Way = "way";
    private const string ByItself = "Decide by itself";
    private const string Encode = "Encode";
    private const string Decode = "Decode";

    private const string Letters = "letters";
    private const string Keep = "Keep them";
    private const string Numbers = "Write their numbers";

    public static TextTool Tool { get; } = new()
    {
        Id = "html-encoding",
        Command = "html",
        Name = "HTML encoding",
        Description = "Encode and decode HTML characters",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uE943",
        OtherWords = ["html entities", "ampersand", "escape html", "nbsp"],
        InputHint = "Paste or type text, or encoded HTML",
        Options =
        [
            new(Way, "Direction", ByItself, Encode, Decode),
            new(Letters, "Letters such as é", Keep, Numbers),
        ],
        Fits = text => Entity().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(@"&(#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|[a-zA-Z][a-zA-Z0-9]{1,8});")]
    private static partial Regex Entity();

    private static TextResult Run(TextInput input)
    {
        if (input.Text.Length == 0)
        {
            return TextResult.Empty;
        }

        // WebUtility leaves names that it doesn't know as they are.
        var decoded = WebUtility.HtmlDecode(input.Text);

        return input.Options[Way] == Encode || (input.Options[Way] == ByItself && decoded == input.Text)
            ? new(Write(input.Text, input.Options[Letters] == Numbers)) { Note = "Encoded" }
            : new(decoded) { Note = "Decoded" };
    }

    private static string Write(string text, bool withNumbers)
    {
        var result = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            _ = text[i] switch
            {
                '&' => result.Append("&amp;"),
                '<' => result.Append("&lt;"),
                '>' => result.Append("&gt;"),
                '"' => result.Append("&quot;"),
                '\'' => result.Append("&#39;"),
                // It looks like a space, so nobody would see it otherwise.
                '\u00A0' => result.Append("&nbsp;"),
                > '~' when withNumbers && i + 1 < text.Length && char.IsSurrogatePair(text, i) =>
                    result.Append(CultureInfo.InvariantCulture, $"&#{char.ConvertToUtf32(text[i], text[++i])};"),
                > '~' when withNumbers && !char.IsSurrogate(text[i]) => result.Append(CultureInfo.InvariantCulture, $"&#{(int)text[i]};"),
                _ => result.Append(text[i]),
            };
        }

        return result.ToString();
    }
}
