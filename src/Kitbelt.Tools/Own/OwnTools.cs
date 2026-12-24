using System.Text.Encodings.Web;
using System.Text.Json;
using Kitbelt.Core;
using Kitbelt.Tools.Prompts;

namespace Kitbelt.Tools.Own;

/// <param name="Problems">What is wrong with those that can't be used, by the name of their folder.</param>
public sealed record OwnToolList(IReadOnlyList<TextTool> Tools, IReadOnlyDictionary<string, string> Problems);

/// <summary>The tools that the user made from scripts. Each one is a folder with a tool.json and what it needs.</summary>
public static class OwnTools
{
    public const string FileName = "tool.json";

    private const string UsualIcon = "\uE756";
    private const long MaxFile = 1024 * 1024;

    // Somebody is typing, and a script that hangs would never show anything.
    private static readonly TimeSpan LiveLimit = TimeSpan.FromSeconds(10);

    /// <summary>The folder with all of them. It isn't there before the first one.</summary>
    public static string FolderIn(string settingsFolder) => Path.Combine(settingsFolder, "tools");

    /// <param name="builtIn">Their commands are taken.</param>
    public static OwnToolList Read(string folder, IEnumerable<Tool> builtIn)
    {
        var tools = new List<TextTool>();
        var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var taken = builtIn.Select(tool => tool.Command).Append("help").ToDictionary(command => command, _ => "a built-in tool");

        foreach (var place in FoldersIn(folder))
        {
            var name = Path.GetFileName(place);
            var command = OwnName.From(name);

            try
            {
                if (ReadFile(Path.Combine(place, FileName)) is not { } text)
                {
                    continue;
                }

                var file = ToolJson.Read(text);

                if (command.Length == 0)
                {
                    throw new ToolJsonMistake("The name of its folder needs letters from a to z, because it is also the command.");
                }

                if (!taken.TryAdd(command, $"the folder {name}"))
                {
                    throw new ToolJsonMistake($"The command {command} belongs to {taken[command]}. Give this folder another name.");
                }

                tools.Add(ToTool(file, command, place));
            }
            catch (Exception problem) when (problem is ToolJsonMistake or IOException or UnauthorizedAccessException)
            {
                problems[name] = problem.Message;
            }
        }

        return new([.. tools.OrderBy(tool => tool.Name, StringComparer.CurrentCultureIgnoreCase)], problems);
    }

    /// <summary>Makes the folder of a new tool, where its script goes.</summary>
    /// <returns>The folder, or why that isn't possible.</returns>
    public static (string? Folder, string? Problem) Add(string folder, string name, string run, IEnumerable<Tool> builtIn)
    {
        var command = OwnName.From(name);
        var place = Path.Combine(folder, command);

        try
        {
            var text = JsonSerializer.Serialize(
                new Dictionary<string, string> { ["name"] = name.Trim(), ["run"] = run.Trim() },
                new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            ToolJson.Read(text);

            if (command.Length == 0)
            {
                return (null, "The name needs letters from a to z, because it is also the command.");
            }

            if (PromptName.IsDevice(command))
            {
                return (null, $"Windows keeps the name {command} for itself. Choose another one.");
            }

            if (command == "help" || builtIn.Any(tool => tool.Command == command) || Directory.Exists(place))
            {
                return (null, $"There is already a tool with the command {command}. Choose another name.");
            }

            Directory.CreateDirectory(place);
            File.WriteAllText(Path.Combine(place, FileName), text);
            return (place, null);
        }
        catch (ToolJsonMistake mistake)
        {
            return (null, mistake.Message);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return (null, $"This can't be saved. {problem.Message}");
        }
    }

    private static string[] FoldersIn(string folder)
    {
        try
        {
            return Directory.Exists(folder) ? [.. Directory.GetDirectories(folder).Order(StringComparer.OrdinalIgnoreCase)] : [];
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string? ReadFile(string path) =>
        !File.Exists(path) ? null
        : new FileInfo(path).Length > MaxFile ? throw new ToolJsonMistake("It is too large.")
        : File.ReadAllText(path);

    private static TextTool ToTool(ToolJson file, string command, string folder) => new()
    {
        // Pins and shortcuts are saved with it, and a later built-in tool may have the same command.
        Id = $"own-{command}",
        Command = command,
        Name = file.Name,
        Description = file.Description ?? $"Runs {file.Run}",
        Group = ToolGroups.Mine,
        Icon = file.Icon ?? UsualIcon,
        OtherWords = file.Words,
        Options = file.Options,
        Folder = folder,
        InputHint = file.Hint ?? "Text for the script, if it needs one",
        RunsWhenAsked = !file.IsLive,
        KeepLines = true,
        Run = input => Run(file, folder, input),
    };

    private static TextResult Run(ToolJson file, string folder, TextInput input)
    {
        // While somebody still types, an empty input only means that nothing is there yet.
        if (file.IsLive && !input.IsComplete && input.Text.Length == 0)
        {
            return TextResult.Empty;
        }

        if (!Directory.Exists(folder))
        {
            return Mistake("The folder of this tool is gone.");
        }

        var variables = file.Options.ToDictionary(
            option => "KITBELT_" + option.Id.ToUpperInvariant().Replace('-', '_'),
            option => input.Options.GetValueOrDefault(option.Id) ?? option.Choices[0]);
        var result = ScriptRun.Run(
            file.Run, folder, variables, input.Text, file.IsLive && !input.IsComplete ? LiveLimit : null, input.Stop);
        var output = WithoutLastBreak(result.Output);

        return result.End switch
        {
            ScriptEnd.Stopped => Mistake("Stopped. The script may have done a part of its work."),
            ScriptEnd.TookTooLong => Mistake($"The script took longer than {LiveLimit.TotalSeconds} seconds. Without \"live\" in its {FileName}, it can take as long as it needs."),
            ScriptEnd.WroteTooMuch => Mistake("The script wrote more than 10 MB, so it was stopped."),
            _ => Result(result.Code, output, result.Errors.Trim()),
        };
    }

    private static TextResult Result(int code, string output, string errors)
    {
        if (code != 0)
        {
            // Some tools, such as those that check something, write what they found to the normal output.
            return errors.Length == 0 && output.Length > 0
                ? new(output) { IsNo = true, Note = $"Ended with code {code}" }
                : Mistake(errors.Length > 0 ? errors : $"The script ended with code {code}, and didn't say why.");
        }

        return output.Length == 0
            ? new(errors) { Note = errors.Length > 0 ? null : "Done, nothing to show" }
            : new(output) { Note = errors.Length > 0 ? "It also wrote warnings" : null };
    }

    private static string WithoutLastBreak(string text)
    {
        text = text.Replace("\r\n", "\n");
        return text.EndsWith('\n') ? text[..^1] : text;
    }

    private static TextResult Mistake(string message) => new("") { Problem = new(message, 0) { IsAboutAll = true } };
}
