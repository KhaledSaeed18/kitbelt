using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Escapes;

/// <summary>
/// Writes text the way it stands between the quotes of code, and turns it back. It sees by itself which way to go.
/// </summary>
public static partial class EscapeTool
{
    private const string Way = "way";
    private const string ByItself = "Decide by itself";
    private const string Add = "Add backslashes";
    private const string Remove = "Remove backslashes";

    private const string Quotes = "quotes";
    private const string Double = "Double, as in JSON";
    private const string Single = "Single";

    private const string Letters = "letters";
    private const string Keep = "Keep them";
    private const string Numbers = @"Write them as \u00e9";

    public static TextTool Tool { get; } = new()
    {
        Id = "escaped-characters",
        Command = "escape",
        Name = "Escaped characters",
        Description = "Add or remove backslashes in text",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uE97C",
        OtherWords = ["escape", "unescape", "backslash", "newline", "string literal"],
        InputHint = @"Paste or type text, or a text with \n and \"" from code",
        Options =
        [
            new(Way, "Direction", ByItself, Add, Remove),
            new(Quotes, "Quotes around it in code", Double, Single),
            new(Letters, "Letters such as é", Keep, Numbers),
        ],
        Fits = text => FromCode().IsMatch(text) && LooksEscaped(text),
        Run = Run,
    };

    /// <summary>A text in quotes with a backslash in it, or JSON that was put into a text.</summary>
    [GeneratedRegex(@"\A\s*("".*\\.*""\s*\z|[{\[]\s*\{?\s*\\"")", RegexOptions.Singleline)]
    private static partial Regex FromCode();

    [GeneratedRegex(@"\A\s*[""']?([A-Za-z]:\\|\\\\\w)")]
    private static partial Regex WindowsPath();

    private static TextResult Run(TextInput input)
    {
        if (input.Text.Length == 0)
        {
            return TextResult.Empty;
        }

        if (input.Options[Way] == Add || (input.Options[Way] == ByItself && !LooksEscaped(input.Text)))
        {
            return new(Write(input.Text, input.Options[Quotes] == Single ? '\'' : '"', input.Options[Letters] == Numbers)) { Note = "Backslashes added" };
        }

        // The quotes around it belong to the code, and not to the text.
        var trimmed = input.Text.AsSpan().Trim();
        var isQuoted = trimmed.Length > 1 && trimmed[0] is '"' or '\'' && trimmed[^1] == trimmed[0];
        var before = isQuoted ? input.Text.IndexOf(trimmed[0]) + 1 : 0;
        var (text, mistake) = Read(isQuoted ? trimmed[1..^1].ToString() : input.Text);

        return mistake is { } at
            ? new("") { Problem = new("No escape starts like this. A backslash itself is written as two.", at + before) }
            : new(text) { Note = "Backslashes removed" };
    }

    /// <summary>
    /// Whether every backslash is the start of an escape. C:\new looks like it too, but is a path. One with two
    /// backslashes, as in code, isn't.
    /// </summary>
    private static bool LooksEscaped(string text) =>
        text.Contains('\\') && (!WindowsPath().IsMatch(text) || text.Contains(@":\\")) && Read(text).Mistake is null;

    private static string Write(string text, char quote, bool withNumbers)
    {
        var result = new StringBuilder(text.Length + 16);

        foreach (var letter in text)
        {
            _ = letter switch
            {
                '\\' => result.Append(@"\\"),
                '\n' => result.Append(@"\n"),
                '\r' => result.Append(@"\r"),
                '\t' => result.Append(@"\t"),
                _ when letter == quote => result.Append('\\').Append(letter),
                < ' ' or '\u007f' or '\u2028' or '\u2029' => result.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}"),
                > '~' when withNumbers => result.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}"),
                _ => result.Append(letter),
            };
        }

        return result.ToString();
    }

    /// <summary>Knows the escapes of JSON, JavaScript, C#, Java, Python, C and Go.</summary>
    /// <returns>The text, or the place of a backslash that starts none.</returns>
    private static (string Text, int? Mistake) Read(string text)
    {
        var result = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\')
            {
                result.Append(text[i]);
                continue;
            }

            var start = i++;

            if (i == text.Length)
            {
                return ("", start);
            }

            switch (text[i])
            {
                case 'n': result.Append('\n'); break;
                case 'r': result.Append('\r'); break;
                case 't': result.Append('\t'); break;
                case 'b': result.Append('\b'); break;
                case 'f': result.Append('\f'); break;
                case 'v': result.Append('\v'); break;
                case 'a': result.Append('\a'); break;
                case 'e': result.Append('\e'); break;
                case '0': result.Append('\0'); break;
                case '\\' or '"' or '\'' or '`' or '/' or '$': result.Append(text[i]); break;

                // A line that goes on below.
                case '\r' when i + 1 < text.Length && text[i + 1] == '\n': i++; break;
                case '\n': break;

                case 'x' or 'u' or 'U':
                    var isInBraces = text[i] == 'u' && i + 1 < text.Length && text[i + 1] == '{';
                    var from = i + (isInBraces ? 2 : 1);
                    var count = isInBraces ? text.IndexOf('}', from) - from : text[i] switch { 'x' => 2, 'u' => 4, _ => 8 };

                    if (count is < 1 or > 8 || from + count > text.Length
                        || !uint.TryParse(text.AsSpan(from, count), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)
                        || code > 0x10FFFF)
                    {
                        return ("", start);
                    }

                    // Half of a letter comes with its other half behind it.
                    _ = code < 0x10000 ? result.Append((char)code) : result.Append(char.ConvertFromUtf32((int)code));
                    i = from + count - (isInBraces ? 0 : 1);
                    break;

                default:
                    return ("", start);
            }
        }

        return (result.ToString(), null);
    }
}
