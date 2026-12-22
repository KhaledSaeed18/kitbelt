using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Patterns;

/// <summary>Shows what a regular expression finds in a text, or replaces it.</summary>
public static class RegexTool
{
    private const string Show = "show";
    private const string Everything = "Matches with places and groups";
    private const string OnlyMatches = "Only the matches";

    private const string Case = "case";
    private const string Different = "Are different";
    private const string Same = "Are the same";

    private const string Lines = "lines";
    private const string EachLine = "The start and end of each line";
    private const string WholeText = "The start and end of the whole text";

    private const string Indent = "          ";

    // Some patterns would run for years on a short text, so there is a limit for one match and for all.
    private static readonly TimeSpan MaxForOne = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxForAll = TimeSpan.FromSeconds(5);
    private const int MaxMatches = 1_000_000;
    private const int MaxPattern = 50_000;
    private const int MaxResult = 50_000_000;

    public static TextTool Tool { get; } = new()
    {
        Id = "regex",
        Name = "Regex",
        Description = "Test a regular expression on your text",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE721",
        OtherWords = ["regular expression", "pattern", "regexp", "match text"],
        InputHint = "Paste or type the text to look through",
        Field = new("pattern", "Pattern", @"A pattern, such as \d+ or /error/i, or s/old/new/ to replace"),
        Options =
        [
            new(Show, "Show", Everything, OnlyMatches),
            new(Case, "Capital and small letters", Different, Same),
            new(Lines, "^ and $ stand for", EachLine, WholeText),
        ],
        KeepLines = true,
        Fits = TypedPattern.LooksLikeOne,
        FitsInField = true,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (input.Field.Length == 0)
        {
            return input.Text.Length == 0 && !input.IsComplete ? TextResult.Empty : new TextResult("") { Note = "Needs a pattern", IsNo = true };
        }

        if (input.Field.Length > MaxPattern)
        {
            return AboutAll($"This pattern is too long. Kitbelt takes up to {Number(MaxPattern)} characters.");
        }

        var typed = TypedPattern.Read(input.Field);
        Regex regex;

        try
        {
            regex = new Regex(typed.Pattern, OptionsFor(typed, input), MaxForOne);
        }
        catch (RegexParseException mistake)
        {
            var (message, position) = PatternMistake.Explain(typed.Pattern, mistake);
            return new TextResult("") { Problem = new(message, typed.PlaceOf(position), InField: true) };
        }

        if (input.Text.Length == 0 && !input.IsComplete)
        {
            return TextResult.Empty;
        }

        try
        {
            return Search(regex);
        }
        catch (RegexMatchTimeoutException)
        {
            return AboutAll(
                "This takes too long, so Kitbelt stopped it. The usual reason is a repeat inside a repeat, such as (a+)+, or a very long text.");
        }
        catch (TooMuchException)
        {
            return AboutAll(
                $"This finds too much to show. Kitbelt stops at {Number(MaxMatches)} matches, or when the result gets too long. Showing only the matches needs less room.");
        }

        TextResult Search(Regex pattern)
        {
            try
            {
                return typed.Replacement is { } replacement
                    ? Replace(pattern, input.Text, replacement)
                    : Find(pattern, input.Text, onlyMatches: input.Options[Show] == OnlyMatches);
            }
            catch (ArgumentOutOfRangeException) when (!pattern.Options.HasFlag(RegexOptions.Compiled))
            {
                // With rare patterns .NET finds a group that ends before it starts. Compiled ones don't.
                return Search(new Regex(typed.Pattern, pattern.Options | RegexOptions.Compiled, MaxForOne));
            }
        }
    }

    private static RegexOptions OptionsFor(TypedPattern typed, TextInput input)
    {
        var options = typed.Flags | RegexOptions.CultureInvariant;

        if (!typed.IsExact)
        {
            options |= input.Options[Case] == Same ? RegexOptions.IgnoreCase : RegexOptions.None;
            options |= input.Options[Lines] == EachLine ? RegexOptions.Multiline : RegexOptions.None;
        }

        return options;
    }

    private static TextResult Find(Regex regex, string text, bool onlyMatches)
    {
        var groups = regex.GetGroupNames().Where(name => name != "0").ToArray();
        var width = Math.Min(20, groups.Select(name => name.Length).DefaultIfEmpty().Max()) + 2;
        var result = new StringBuilder();
        var count = 0;
        var line = 1;
        var lineStart = 0;
        var seen = 0;

        foreach (var match in Matches(regex, text))
        {
            result.Append(count++ == 0 ? "" : "\n");

            if (onlyMatches)
            {
                result.Append(match.ValueSpan);
            }
            else
            {
                while (text.IndexOf('\n', seen, match.Index - seen) is >= 0 and var end)
                {
                    line++;
                    lineStart = seen = end + 1;
                }

                // One long line would take forever if every match looked at all of it.
                seen = match.Index;

                result.Append(string.Create(CultureInfo.InvariantCulture, $"{line}:{match.Index - lineStart + 1}").PadRight(Indent.Length - 1)).Append(' ');
                Write(result, match, Indent);

                foreach (var name in groups)
                {
                    result.Append('\n').Append(Indent).Append(name.PadRight(width - 1)).Append(' ');
                    Write(result, match.Groups[name], Indent + new string(' ', width));
                }
            }

            ThrowIfTooLong(result);
        }

        return new TextResult(result.ToString())
        {
            Note = count == 0 ? "Nothing found" : count == 1 ? "1 match" : $"{Number(count)} matches",
            IsNo = count == 0,
        };
    }

    /// <summary>Shows line ends, and says when there is nothing to see.</summary>
    private static void Write(StringBuilder result, Group group, string indent)
    {
        if (group.Length == 0)
        {
            result.Append(group.Success ? "(empty)" : "(not used)");
            return;
        }

        var first = true;

        foreach (var line in group.ValueSpan.Split('\n'))
        {
            if (!first)
            {
                result.Append('↵');

                if (line.Start.Value < group.Length)
                {
                    result.Append('\n').Append(indent);
                }
            }

            result.Append(group.ValueSpan[line]);
            first = false;
            ThrowIfTooLong(result);
        }
    }

    private static TextResult Replace(Regex regex, string text, string replacement)
    {
        var result = new StringBuilder(text.Length);
        var count = 0;
        var kept = 0;

        // Repeating a long match or the whole text many times could fill the memory in a single step.
        var repeats = (long)replacement.Count(letter => letter == '$');
        var takesWholeText = replacement.Contains("$_") || replacement.Contains("$`") || replacement.Contains("$'");

        foreach (var match in Matches(regex, text))
        {
            if (repeats * (takesWholeText ? text.Length : match.Length) - text.Length > MaxResult)
            {
                throw new TooMuchException();
            }

            result.Append(text, kept, match.Index - kept).Append(match.Result(replacement));
            kept = match.Index + match.Length;
            count++;

            ThrowIfTooLong(result, text.Length);
        }

        result.Append(text, kept, text.Length - kept);

        return new TextResult(result.ToString())
        {
            Note = count == 0 ? "Nothing to replace" : $"{Number(count)} replaced",
        };
    }

    private static IEnumerable<Match> Matches(Regex regex, string text)
    {
        var clock = Stopwatch.StartNew();
        var count = 0;

        for (var match = regex.Match(text); match.Success; match = match.NextMatch())
        {
            if (++count > MaxMatches)
            {
                throw new TooMuchException();
            }

            yield return match;

            if (clock.Elapsed > MaxForAll)
            {
                throw new RegexMatchTimeoutException();
            }
        }
    }

    private static void ThrowIfTooLong(StringBuilder result, int expected = 0)
    {
        if (result.Length - expected > MaxResult)
        {
            throw new TooMuchException();
        }
    }

    private static string Number(int number) => number.ToString("N0", CultureInfo.InvariantCulture);

    private static TextResult AboutAll(string message) => new("") { Problem = new(message, 0) { IsAboutAll = true } };

    private sealed class TooMuchException : Exception;
}
