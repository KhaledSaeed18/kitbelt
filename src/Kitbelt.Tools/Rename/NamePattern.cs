using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Rename;

/// <summary>What the new names are made of: text, and words in braces such as {n}.</summary>
internal sealed partial class NamePattern
{
    private readonly List<(string Text, string? Word, string Start)> _parts = [];

    public NamePattern(string typed)
    {
        var end = 0;

        foreach (Match word in Words().Matches(typed))
        {
            _parts.Add((typed[end..word.Index], word.Groups["word"].Value.ToLowerInvariant(), word.Groups["start"].Value));
            end = word.Index + word.Length;
        }

        _parts.Add((typed[end..], null, ""));
    }

    /// <param name="found">What was found in the name, for the $1 of a pattern. Null to take the text as it is.</param>
    /// <param name="number">0 for the first file.</param>
    public string Fill(Match? found, int number, string name, DateTime changed)
    {
        var filled = new StringBuilder();

        foreach (var (text, word, start) in _parts)
        {
            filled.Append(found is null ? text : found.Result(text));
            filled.Append(word switch
            {
                "n" => Number(start, number),
                "name" => name,
                "date" => changed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                _ => "",
            });
        }

        return filled.ToString();
    }

    /// <summary>The first number is the one that was written, and so is how many digits it has.</summary>
    private static string Number(string start, int number) =>
        ((start.Length == 0 ? 1 : long.Parse(start, CultureInfo.InvariantCulture)) + number)
        .ToString(CultureInfo.InvariantCulture).PadLeft(start.Length, '0');

    /// <summary>In a pattern, ${name} is a part that was found, and not one of these.</summary>
    [GeneratedRegex(@"(?<!\$)\{((?<word>n)(:(?<start>[0-9]{1,9}))?|(?<word>name|date))\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
