using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>What --help shows. It is made from what the tools say about themselves.</summary>
internal static class Help
{
    public static string Overview(IReadOnlyList<Tool> tools)
    {
        var width = tools.Max(tool => tool.Command.Length) + 2;
        var result = new StringBuilder("Kitbelt's tools in a terminal.\n\n  kitbelt <tool> [text or file] [options]\n");

        foreach (var group in tools.GroupBy(tool => tool.Group))
        {
            result.Append('\n').Append(group.Key.Name).Append('\n');

            foreach (var tool in group)
            {
                result.Append("  ").Append(tool.Command.PadRight(width)).Append(tool.Description).Append('\n');
            }
        }

        return result.Append("""

            A pipe works too, such as: git log -1 --format=%ct | kitbelt dates
            kitbelt <tool> --help shows the options of a tool.
            Those of Kitbelt change nothing on this PC. Ending a process needs the app.

            """.ReplaceLineEndings("\n")).ToString();
    }

    public static string Of(Tool tool)
    {
        var text = tool as TextTool;
        var usage = tool switch
        {
            TextTool { SecondInputHint: not null } => " <text or file> <text or file>",
            TextTool => " [text or file]",
            _ => " [search]",
        };
        var result = new StringBuilder($"{tool.Name}: {tool.Description}.\n\n  kitbelt {tool.Command}{usage}");
        var options = tool.Options.Where(option => !option.IsOnlyForApp).ToArray();
        var parts = new List<(string Name, string Meaning, IReadOnlyList<string> Choices)>();

        if (text?.Field is { } field)
        {
            parts.Add(($"--{field.Id}", field.IsOftenFile ? $"{field.Hint}, or a file with it" : field.Hint, []));
        }

        parts.AddRange(options.Select(option => ($"--{option.Id}", option.Name, option.Choices)));

        var width = parts.Select(part => part.Name.Length).DefaultIfEmpty().Max() + 2;
        var hint = text?.InputHint ?? (tool as ListTool)?.SearchHint;

        result.Append(parts.Count > 0 ? " [options]\n\n" : "\n\n").Append(hint).Append(".\n");

        foreach (var (name, meaning, choices) in parts)
        {
            result.Append("\n  ").Append(name.PadRight(width)).Append(meaning).Append('\n');

            foreach (var choice in choices)
            {
                result.Append(' ', width + 4).Append(choice).Append(choice == choices[0] ? " (default)\n" : "\n");
            }
        }

        if (options.Length > 0)
        {
            result.Append("\nPart of a choice is enough, when no other one has it.\n");
        }

        return result.ToString();
    }
}
