using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>
/// Finds the choice of an option from a part of it. The choices are written for the app, and nobody wants to
/// type "UUID version 7, sorted by time".
/// </summary>
internal static partial class Choice
{
    /// <exception cref="UsageMistake">No choice fits, or several do.</exception>
    public static string Find(ToolOption option, string typed)
    {
        if (option.Choices.FirstOrDefault(choice => choice.Equals(typed, StringComparison.OrdinalIgnoreCase)) is { } exact)
        {
            return exact;
        }

        var found = typed.Length == 0
            ? []
            : option.Choices.Where(choice => choice.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).ToArray();

        if (found.Length == 0)
        {
            var words = Words(typed);
            found = [.. option.Choices.Where(choice => words.Length > 0 && Fits(Words(choice), words))];
        }

        return found switch
        {
            [var only] => only,
            [] => throw new UsageMistake($"--{option.Id} has no choice \"{typed}\". It can be:{List(option.Choices)}"),
            _ => throw new UsageMistake($"--{option.Id} \"{typed}\" fits more than one choice:{List(found)}"),
        };
    }

    public static string List(IEnumerable<string> choices) => string.Concat(choices.Select(choice => "\n  " + choice));

    /// <summary>Every typed word starts one of the choice, or together they start it, as sha256 does with SHA-256.</summary>
    private static bool Fits(string[] choice, string[] typed) =>
        typed.All(word => choice.Any(known => known.StartsWith(word, StringComparison.OrdinalIgnoreCase)))
        || string.Concat(choice).StartsWith(string.Concat(typed), StringComparison.OrdinalIgnoreCase);

    private static string[] Words(string text) => [.. Word().Matches(text).Select(match => match.Value)];

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}
