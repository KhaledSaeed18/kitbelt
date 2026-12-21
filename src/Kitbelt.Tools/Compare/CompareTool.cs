using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.Base64;

namespace Kitbelt.Tools.Compare;

/// <summary>Shows what differs between two texts, lists or files.</summary>
public static class CompareTool
{
    private const string Way = "way";
    private const string ByItself = "Decide by itself";
    private const string Lines = "Line by line";
    private const string Words = "Word by word";
    private const string Lists = "As lists, in any order";

    private const string Show = "show";
    private const string OnlyDifferences = "Only what differs";
    private const string Everything = "Everything";

    private const string Ignore = "ignore";
    private const string Nothing = "Nothing";
    private const string Spaces = "Spaces and empty lines";
    private const string Capitals = "Capital letters";
    private const string Both = "Both";

    // Longer lines than this are paragraphs, or a whole file without line breaks.
    private const int LongLines = 200;
    private const int MaxFile = 100 * 1024 * 1024;

    public static TextTool Tool { get; } = new()
    {
        Id = "compare-texts",
        Command = "compare",
        Name = "Compare texts",
        Description = "See what differs between two texts or lists",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE89A",
        OtherWords = ["diff", "difference", "compare lists", "compare files", "changes"],
        InputHint = "Paste or type a text, or the path of a file",
        SecondInputHint = "And here the one to compare it with",
        Options =
        [
            new(Way, "Compare", ByItself, Lines, Words, Lists),
            new(Show, "Show", OnlyDifferences, Everything),
            new(Ignore, "Ignore", Nothing, Spaces, Capitals, Both),
        ],
        KeepLines = true,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (!input.IsComplete && (input.Text.Length == 0 || input.Second.Length == 0))
        {
            return input.Text.Length == input.Second.Length
                ? TextResult.Empty
                : new TextResult("") { Note = "Needs two texts", IsNo = true };
        }

        string first;
        string second;

        try
        {
            first = Read(input.Text);
            second = Read(input.Second);
        }
        catch (FileMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, 0) { IsAboutAll = true } };
        }

        var ignore = input.Options[Ignore];
        var sameness = new Sameness(ignore is Spaces or Both, ignore is Capitals or Both);
        var way = input.Options[Way];
        var everything = input.Options[Show] == Everything;

        if (way == ByItself)
        {
            way = HasLongLines(first) || HasLongLines(second) ? Words : Lines;
        }

        var report = way switch
        {
            Lists => Report.OfLists(first, second, sameness, everything),
            // With spaces ignored, "a b" and "ab" are the same, although the words aren't.
            Words when sameness.AreSame(first, second) => new Report("", 0, 0),
            Words => Report.OfWords(first, second, sameness, everything),
            _ => Report.OfLines(first, second, sameness, everything),
        };

        if (report.Text.Length == 0)
        {
            return new TextResult(way == Lists ? "Both lists hold the same."
                : first == second ? "Both texts are the same."
                : ignore switch
                {
                    Spaces => "Both texts are the same, apart from spaces and empty lines.",
                    Capitals => "Both texts are the same, apart from capital letters.",
                    _ => "Both texts are the same, apart from spaces, empty lines and capital letters.",
                })
            {
                Note = "No differences",
            };
        }

        return new TextResult(report.Text)
        {
            Note = way != Lists && ignore == Nothing && new Sameness(true, false).AreSame(first, second) ? "Only spaces differ"
                : way != Lists && ignore == Nothing && new Sameness(false, true).AreSame(first, second) ? "Only capitals differ"
                : $"{Number(report.Added)} added, {Number(report.Removed)} removed",
            IsNo = true,
        };
    }

    private static bool HasLongLines(string text) => text.Length / (text.AsSpan().Count('\n') + 1) > LongLines;

    /// <summary>The text, or what is in the file when it is the path of one.</summary>
    private static string Read(string text)
    {
        if (TypedFile.In(text) is not { } file)
        {
            return text;
        }

        if (file.Length > MaxFile)
        {
            throw new FileMistake($"{file.Name} is too large. Kitbelt compares files of up to 100 MB.");
        }

        try
        {
            using var data = TypedFile.OpenShared(file);
            using var copy = new MemoryStream();
            data.CopyTo(copy);
            var bytes = copy.ToArray();

            return TextBytes.Read(bytes)?.Text.Replace("\r\n", "\n").Replace('\r', '\n')
                ?? throw new FileMistake($"{file.Name} isn't text{(TextBytes.KindOf(bytes) is { } kind ? $", but {kind}" : "")}. The Hashes tool can tell whether two files are the same.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new FileMistake($"Kitbelt can't read this file. {problem.Message}");
        }
    }

    private static string Number(int number) => number.ToString("N0", CultureInfo.InvariantCulture);

    private sealed class FileMistake(string message) : Exception(message);
}
