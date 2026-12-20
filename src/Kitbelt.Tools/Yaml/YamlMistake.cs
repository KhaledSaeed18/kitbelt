using YamlDotNet.Core;

namespace Kitbelt.Tools.Yaml;

/// <summary>Why a text isn't YAML, or can't become JSON, in words that help to repair it.</summary>
/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class YamlMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;

    /// <param name="problem">What the YAML reader says.</param>
    public static YamlMistake From(string text, YamlException problem)
    {
        var at = (int)Math.Clamp(problem.Start.Index, 0, text.Length);
        var isEnd = text.AsSpan(at).IsWhiteSpace();

        bool Says(string words) => problem.Message.Contains(words, StringComparison.Ordinal);

        if (Says(" tab ") && FindTab(text, at) is { } tab)
        {
            return new("YAML doesn't allow tabs at the start of a line. Use spaces.", tab);
        }

        var message =
            Says("invalid mapping") ?
                "This colon doesn't fit here. Check the spaces at the start of the line, or put the value in quotes."
            : Says("expected ',' or ']'") ? isEnd ? "A [ is never closed." : "A comma or a ] is missing before this."
            : Says("expected ',' or '}'") ? isEnd ? "A { is never closed." : "A comma or a } is missing before this."
            : Says("expected key") || Says("expected '-'") || Says("expected <document") ?
                "This doesn't fit what is above it. Check the quotes, and the spaces at the start of the line."
            : Says("not allowed in this context") ? "This can't start here. Put it on a line of its own."
            : Says("expected node content") ? "A value is missing before this."
            : Says("expected comment or line break") ? "After | or >, the text has to start on the next line."
            : Says("expected ':'") ? "A colon is missing after the name."
            : Says("cannot start any token") && !isEnd ? $"A value can't start with {text[at]}. Put it in quotes."
            : Says("unknown escape") ? "This has a \\ that YAML doesn't know. Between single quotes, a \\ is only a \\."
            : Says("quoted scalar") ? "This text isn't closed, or its next lines need spaces at the start."
            : $"{char.ToUpperInvariant(problem.Message[0])}{problem.Message[1..].TrimEnd('.', ',')}.";

        return new(message, at);
    }

    /// <summary>The reader gives the place of the value before the tab. This finds the tab itself.</summary>
    private static int? FindTab(string text, int at)
    {
        var lineStart = at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;

        for (var next = lineStart; next < text.Length; next++)
        {
            if (text[next] == '\t')
            {
                return next;
            }

            if (text[next] != ' ')
            {
                next = text.IndexOf('\n', next);

                if (next < 0)
                {
                    return null;
                }
            }
        }

        return null;
    }
}
