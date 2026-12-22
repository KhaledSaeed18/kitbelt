using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>What was typed behind the name of a tool.</summary>
/// <param name="Texts">Texts and files, in their order. "-" is what comes from the pipe.</param>
/// <param name="Field">What the field of the tool gets, or null when it wasn't named.</param>
/// <param name="Options">The choice for every option of the tool, by option id.</param>
internal sealed record Arguments(
    IReadOnlyList<string> Texts, string? Field, IReadOnlyDictionary<string, string> Options, bool WantsHelp)
{
    public const string Pipe = "-";

    /// <exception cref="UsageMistake">Something in it isn't known.</exception>
    public static Arguments Read(Tool tool, IReadOnlyList<string> typed)
    {
        var texts = new List<string>();
        var options = tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);
        string? field = null;
        var onlyTexts = false;

        for (var at = 0; at < typed.Count; at++)
        {
            var argument = typed[at];

            if (onlyTexts || !IsOption(argument))
            {
                texts.Add(argument);
                continue;
            }

            if (argument == "--")
            {
                onlyTexts = true;
                continue;
            }

            if (IsHelp(argument))
            {
                return new Arguments(texts, field, options, WantsHelp: true);
            }

            var equals = argument.IndexOf('=');
            var name = equals < 0 ? argument : argument[..equals];
            var id = name.StartsWith("--", StringComparison.Ordinal) ? name[2..].ToLowerInvariant() : "";
            var option = tool.Options.FirstOrDefault(option => option.Id == id && !option.IsOnlyForApp);
            var isField = tool is TextTool { Field: { } known } && known.Id == id;

            if (option is null && !isField)
            {
                throw new UsageMistake(
                    $"There is no option {name}. kitbelt {tool.Command} --help shows them.\n"
                    + "If it is the text itself, put -- in front of it.");
            }

            if (equals < 0 && at + 1 == typed.Count)
            {
                throw new UsageMistake(option is null
                    ? $"{name} needs something behind it. {((TextTool)tool).Field!.Hint}."
                    : $"{name} needs one of these behind it:{Choice.List(option.Choices)}");
            }

            var value = equals < 0 ? typed[++at] : argument[(equals + 1)..];

            if (option is null)
            {
                field = value;
            }
            else
            {
                options[id] = Choice.Find(option, value);
            }
        }

        return new Arguments(texts, field, options, WantsHelp: false);
    }

    public static bool IsHelp(string argument) =>
        argument.Equals("--help", StringComparison.OrdinalIgnoreCase) || argument is "-h" or "-?" or "/?";

    /// <summary>A number below zero is a text, such as a date before 1970.</summary>
    private static bool IsOption(string argument) =>
        argument == "/?" || (argument.Length > 1 && argument[0] == '-' && !char.IsAsciiDigit(argument[1]));
}
