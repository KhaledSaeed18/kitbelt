using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Calculate;

/// <summary>Calculates every line, with percentages and units.</summary>
public static partial class CalculatorTool
{
    public static TextTool Tool { get; } = new()
    {
        Id = "calculator",
        Command = "calc",
        Name = "Calculator",
        Description = "Numbers, units and percentages",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE8EF",
        OtherWords = ["math", "percent", "units", "unit converter", "sum", "calculate", "convert units"],
        InputHint = "Type a sum, such as 1200 - 15% or 1.5 GB in MB, or several below each other and then sum",
        KeepLines = true,
        Fits = LooksLikeSum,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var results = new List<string>();
        var notes = new List<string?>();

        Quantity? total = null;
        SumMistake? noTotal = null;
        var reader = new SumReader(() => noTotal is not null ? throw noTotal : total ?? new Quantity(Exact.Zero));
        var start = 0;
        var needsTotal = UsesTotal().IsMatch(input.Text);

        foreach (var line in input.Text.Split('\n'))
        {
            input.Stop.ThrowIfCancellationRequested();

            if (StartOf(line) is { } first)
            {
                try
                {
                    noTotal = noTotal is null ? null : new SumMistake(noTotal.Message, first);
                    var result = reader.Read(line, first);
                    results.Add(result.Text);
                    notes.Add(result.Note);

                    if (needsTotal && !UsesTotal().IsMatch(line[first..]))
                    {
                        (total, noTotal) = AddTo(total, noTotal, result.Quantity);
                    }
                }
                catch (SumMistake mistake)
                {
                    return new TextResult("") { Problem = new(mistake.Message, start + mistake.Position) };
                }
            }
            else
            {
                // An empty one stays, so every result is next to its sum.
                results.Add("");
            }

            start += line.Length + 1;
        }

        return new TextResult(string.Join('\n', results).TrimEnd('\n'))
        {
            // With several sums, what was guessed only shows when it was the same for all of them.
            Note = notes.Count <= 1 || (notes[0] is not null && notes.Distinct().Count() == 1) ? notes.FirstOrDefault() : $"{notes.Count} results",
        };
    }

    /// <summary>Only a line with the word sum needs the total, so what can't be added up is no mistake before that.</summary>
    private static (Quantity? Total, SumMistake? NoTotal) AddTo(Quantity? total, SumMistake? noTotal, Quantity more)
    {
        if (total is null || noTotal is not null)
        {
            return (noTotal is null ? more : total, noTotal);
        }

        try
        {
            return (SumReader.Add(total, more, 0), null);
        }
        catch (SumMistake mistake)
        {
            return (total, mistake);
        }
    }

    /// <summary>Where the sum of a line starts, behind a name such as "Rent:", or null when there is none.</summary>
    private static int? StartOf(string line)
    {
        var start = Name().Match(line).Length;
        var sum = line.AsSpan(start).Trim();

        return sum.IsEmpty || sum[0] == '#' || sum.StartsWith("//") ? null : start;
    }

    private static bool LooksLikeSum(string text)
    {
        const int longest = 500;

        if (text.Length > longest || !text.AsSpan().ContainsAnyInRange('0', '9'))
        {
            return false;
        }

        var reader = new SumReader(() => new Quantity(Exact.Zero));

        try
        {
            // All of them are read, because each one has to be right.
            return text.Split('\n').Where(line => StartOf(line) is not null).Select(line => reader.Read(line, StartOf(line)!.Value)).ToList().Exists(result => result.IsSum);
        }
        catch (SumMistake)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^\s*\p{L}[^:]{0,100}:")]
    private static partial Regex Name();

    [GeneratedRegex(@"\b(sum|total)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsesTotal();
}
