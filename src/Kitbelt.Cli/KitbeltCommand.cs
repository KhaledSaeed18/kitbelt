using System.Reflection;
using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>Runs one command. A tool gives the same result here as in the app.</summary>
internal sealed class KitbeltCommand(IReadOnlyList<Tool> tools, Terminal terminal)
{
    /// <summary>Everything worked, and the answer isn't no.</summary>
    public const int Yes = 0;

    /// <summary>There is a mistake in the input, or the answer is no.</summary>
    public const int No = 1;

    /// <summary>The command was typed wrong.</summary>
    public const int WrongUsage = 2;

    // Aiming at the screen and staying awake need a program that keeps running.
    private readonly IReadOnlyList<Tool> _tools = [.. tools.Where(tool => tool is TextTool or ListTool { IsOnlyForApp: false })];

    /// <summary>What is wrong with tools of the user's own that can't be used, by the name of their folder.</summary>
    public IReadOnlyDictionary<string, string> Problems { get; init; } = new Dictionary<string, string>();

    public int Run(IReadOnlyList<string> typed)
    {
        var name = "kitbelt";

        try
        {
            var isHelp = typed.Count > 0 && typed[0].Equals("help", StringComparison.OrdinalIgnoreCase);

            if (typed.Count == (isHelp ? 1 : 0) || Arguments.IsHelp(typed[0]))
            {
                terminal.Output.Write(Help.Overview(_tools));
                terminal.Output.Flush();

                foreach (var (folder, problem) in Problems)
                {
                    Note($"Your tool {folder} can't be used. {problem}");
                }

                return Yes;
            }

            if (typed[0].ToLowerInvariant() is "--version" or "-v")
            {
                terminal.Output.Write($"kitbelt {Version()}\n");
                return Yes;
            }

            var tool = Find(typed[isHelp ? 1 : 0]);
            name = $"kitbelt {tool.Command}";
            var arguments = Arguments.Read(tool, [.. typed.Skip(isHelp ? 2 : 1)]);

            if (isHelp || arguments.WantsHelp)
            {
                terminal.Output.Write(Help.Of(tool));
                return Yes;
            }

            return tool is ListTool list
                ? Show(list, arguments)
                : new TextRun((TextTool)tool, arguments, terminal, Note).Run();
        }
        catch (UsageMistake mistake)
        {
            Note(mistake.Message);
            return WrongUsage;
        }
        catch (InputMistake mistake)
        {
            Note(mistake.Message);
            return No;
        }
        catch (OutOfMemoryException)
        {
            Note("This is too much for the memory of this PC. Try a smaller part of it.");
            return No;
        }

        void Note(string message) => terminal.Notes.Write($"{name}: {message}\n");

        int Show(ListTool list, Arguments arguments)
        {
            var search = string.Join(' ', arguments.Texts);
            ListAnswer answer;

            try
            {
                answer = list.Answer is { } ask
                    ? ask(search, arguments.Options, CancellationToken.None)
                    : new(ListSearch.FindWhole(list.Read(arguments.Options), search), list.NothingFound(search));
            }
            catch (Exception mistake) when (mistake is not OutOfMemoryException)
            {
                throw new InputMistake($"{list.Name} can't be read. {mistake.Message}");
            }

            if (answer.Sections.Count == 0)
            {
                Note(answer.Nothing);
                return No;
            }

            terminal.Output.Write(Rows.Write(answer.Sections, terminal.Width));
            return Yes;
        }
    }

    private Tool Find(string typed)
    {
        if (_tools.FirstOrDefault(tool => tool.Command.Equals(typed, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            return known;
        }

        if (Problems.FirstOrDefault(entry => entry.Key.Equals(typed, StringComparison.OrdinalIgnoreCase)) is { Key: not null } own)
        {
            throw new InputMistake($"This tool of yours can't be used. {own.Value}");
        }

        // The search of the app knows other words for a tool, and forgives a wrong letter.
        var similar = new ToolSearch(tools).Find(typed);

        if (similar is [var first, ..] && !_tools.Contains(first))
        {
            throw new UsageMistake($"{first.Name} only works in the app.");
        }

        var commands = similar.Where(_tools.Contains).Take(3).Select(tool => tool.Command).ToArray();

        throw new UsageMistake(
            $"There is no tool \"{typed}\". "
            + (commands.Length > 0 ? $"Did you mean {string.Join(" or ", commands)}? " : "")
            + "kitbelt without anything behind it lists them all.");
    }

    /// <summary>Such as 0.1.0 (9eaf39c), with the commit it was built from.</summary>
    private static string Version()
    {
        var version = typeof(KitbeltCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var commit = version.IndexOf('+');

        return commit < 0 ? version : $"{version[..commit]} ({version[(commit + 1)..Math.Min(version.Length, commit + 8)]})";
    }
}
