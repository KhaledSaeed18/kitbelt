using System.Globalization;
using System.Text;

namespace Kitbelt.Tools.Code;

/// <summary>Texts as code writes them.</summary>
internal static class Quoted
{
    /// <summary>With double quotes, for C#, JavaScript and Python.</summary>
    public static string Double(string text) => $"\"{Escape(text, '"')}\"";

    /// <summary>With single quotes, for Dart, where a $ would begin a variable.</summary>
    public static string Dart(string text) => $"'{Escape(text, '\'').Replace("$", "\\$", StringComparison.Ordinal)}'";

    /// <summary>Several lines as they are, between enough quotes, for C#.</summary>
    public static string Raw(string text, string indent)
    {
        var quotes = new string('"', Math.Max(3, LongestRun(text) + 1));
        var lines = text.ReplaceLineEndings("\n").Split('\n').Select(line => line.Length == 0 ? "" : indent + line);
        return $"{quotes}\n{string.Join('\n', lines)}\n{indent}{quotes}";
    }

    private static int LongestRun(string text)
    {
        var (longest, run) = (0, 0);

        foreach (var letter in text)
        {
            run = letter == '"' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }

    private static string Escape(string text, char quote)
    {
        var result = new StringBuilder(text.Length);

        foreach (var letter in text)
        {
            _ = letter switch
            {
                '\\' => result.Append(@"\\"),
                '\n' => result.Append(@"\n"),
                '\r' => result.Append(@"\r"),
                '\t' => result.Append(@"\t"),
                _ when letter == quote => result.Append('\\').Append(quote),
                _ when char.IsControl(letter) || letter is '\u2028' or '\u2029' => result.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}"),
                _ => result.Append(letter),
            };
        }

        return result.ToString();
    }
}
