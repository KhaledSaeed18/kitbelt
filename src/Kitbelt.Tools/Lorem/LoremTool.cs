using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Lorem;

/// <summary>Makes text without a meaning, to see how a page looks with one.</summary>
public static class LoremTool
{
    private const int Most = 1_000;

    private const string Kind = "kind";
    private const string Paragraphs = "Paragraphs";
    private const string Sentences = "Sentences";
    private const string JustWords = "Words";

    private const string Form = "form";
    private const string Plain = "Text";
    private const string Html = "HTML";

    private const string Start = "Lorem ipsum dolor sit amet, consectetur adipiscing elit";

    private static readonly string[] Words =
        ("ad adipiscing aliqua aliquip amet anim aute cillum commodo consectetur consequat culpa cupidatat deserunt do dolor dolore "
        + "duis ea eiusmod elit enim esse est et eu ex excepteur exercitation fugiat id in incididunt ipsum irure labore laboris "
        + "laborum lorem magna minim mollit nisi non nostrud nulla occaecat officia pariatur proident qui quis reprehenderit sed "
        + "sint sit sunt tempor ullamco ut velit veniam voluptate").Split(' ');

    public static TextTool Tool { get; } = new()
    {
        Id = "lorem-ipsum",
        Command = "lorem",
        Name = "Lorem ipsum",
        Description = "Create placeholder text",
        Group = ToolGroups.Text,
        Section = "Generate",
        Icon = "\uE8E4",
        OtherWords = ["placeholder", "dummy text", "filler text", "sample text"],
        InputHint = "Type how many to make",
        Options = [new(Kind, "Make", Paragraphs, Sentences, JustWords), new(Form, "Write it as", Plain, Html)],
        Again = "New",
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var text = input.Text.Trim();
        var count = 1;

        if (text.Length > 0 && (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count is < 1 or > Most))
        {
            return new("") { Problem = new(string.Create(CultureInfo.InvariantCulture, $"Type a number from 1 to {Most:N0}."), input.Text.IndexOf(text[0])) };
        }

        // It always starts the same way, so that everybody sees it isn't the real text.
        string[] paragraphs = input.Options[Kind] switch
        {
            Sentences => [string.Join(' ', Enumerable.Range(0, count).Select(Sentence))],
            JustWords => [string.Join(' ', Start.ToLowerInvariant().Replace(",", "").Split(' ').Take(count).Concat(Some(Math.Max(0, count - 8))))],
            _ => [.. Enumerable.Range(0, count).Select(at => string.Join(' ', Enumerable.Range(at == 0 ? 0 : 1, Random.Shared.Next(4, 8)).Select(Sentence)))],
        };

        return new(input.Options[Form] == Html ? string.Join('\n', paragraphs.Select(paragraph => $"<p>{paragraph}</p>")) : string.Join("\n\n", paragraphs));
    }

    private static string Sentence(int at)
    {
        if (at == 0)
        {
            return Start + ".";
        }

        var words = Some(Random.Shared.Next(6, 16));
        words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];

        // Long sentences have a comma somewhere in the middle.
        if (words.Length > 9)
        {
            words[Random.Shared.Next(3, words.Length - 4)] += ",";
        }

        return string.Join(' ', words) + ".";
    }

    /// <summary>None of them twice in a row.</summary>
    private static string[] Some(int count)
    {
        var words = new string[count];

        for (var i = 0; i < count; i++)
        {
            do
            {
                words[i] = Words[Random.Shared.Next(Words.Length)];
            }
            while (i > 0 && words[i] == words[i - 1]);
        }

        return words;
    }
}
