using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Base64;

namespace Kitbelt.Tools.Statistics;

/// <summary>Counts what is in a text.</summary>
public static partial class StatisticsTool
{
    private const int WordsPerMinute = 240;

    public static TextTool Tool { get; } = new()
    {
        Id = "text-statistics",
        Command = "count",
        Name = "Text statistics",
        Description = "Count characters, words and lines",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE9F9",
        OtherWords = ["word count", "character count", "count words", "length", "bytes", "count lines"],
        InputHint = "Paste or type text",
        TakesBytes = true,
        KeepLines = true,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var original = input.Text;
        long? size = null;

        // A file has its own bytes, with a mark at the start or two for every line break.
        if (input.Data is { } data)
        {
            var bytes = new MemoryStream();
            data.CopyTo(bytes);
            size = bytes.Length;

            if (TextBytes.Read(bytes.ToArray()) is not { } read)
            {
                return new("") { Problem = new("This isn't text.", 0) { IsAboutAll = true } };
            }

            original = read.Text;
        }

        if (original.Length == 0)
        {
            return TextResult.Empty;
        }

        // Every line break is one character, as it is in the text of most apps.
        var text = original.ReplaceLineEndings("\n");
        var lines = text.Split('\n');
        var letters = StringInfo.ParseCombiningCharacters(text);
        var words = Words().Count(text);
        var seconds = words * 60 / WordsPerMinute;

        var counts = new List<(string Name, string Value)>
        {
            ("Characters", Number(letters.Length)),
            ("Without spaces", Number(letters.Count(at => !char.IsWhiteSpace(text[at])))),
            ("Words", Number(words)),
            ("Sentences", Number(Sentences().Count(text))),
            ("Lines", Number(lines.Length - (text.EndsWith('\n') ? 1 : 0))),
            ("Paragraphs", Number(Paragraphs().Count(text))),
            ("Longest line", Number(lines.Max(line => line.Length == 0 ? 0 : new StringInfo(line).LengthInTextElements))),
            // Of the text as it is, because these are for files and databases.
            size is null ? ("Bytes as UTF-8", Number(Encoding.UTF8.GetByteCount(original))) : ("Bytes", Number(size.Value)),
            ("Length in code", Number(original.Length)),
            ("Time to read", seconds < 60 ? "less than a minute" : $"about {Number((seconds + 30) / 60)} min"),
        };

        var width = counts.Max(count => count.Name.Length) + 2;
        return new(string.Join('\n', counts.Select(count => count.Name.PadRight(width) + count.Value)));
    }

    private static string Number(long number) => number.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Don't, well-known, 1.5 and me@example.com are one word each.</summary>
    [GeneratedRegex(@"[\p{L}\p{N}][\p{L}\p{N}\p{M}]*(?:['’._@:/-]+[\p{L}\p{N}][\p{L}\p{N}\p{M}]*)*")]
    private static partial Regex Words();

    /// <summary>Ends with a mark before a space, or with the paragraph.</summary>
    [GeneratedRegex(@"[\p{L}\p{N}](?:[^.!?…\n]|[.!?…]+(?![.!?…""'”’)\]]*(?:\s|\z))|\n(?!\s*\n))*")]
    private static partial Regex Sentences();

    [GeneratedRegex(@"\S(?:[^\n]|\n(?![^\S\n]*(?:\n|\z)))*")]
    private static partial Regex Paragraphs();
}
