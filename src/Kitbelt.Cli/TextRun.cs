using Kitbelt.Core;

namespace Kitbelt.Cli;

/// <summary>Runs a text tool once: collects its input, and writes its result and what there is to say about it.</summary>
/// <param name="note">Writes a line for the user, apart from the result.</param>
internal sealed class TextRun(TextTool tool, Arguments arguments, Terminal terminal, Action<string> note)
{
    private const long MaxField = 1024 * 1024;

    // An argument that could be the name of a file that isn't there.
    private string? _maybeFile;

    public int Run()
    {
        var wanted = tool.SecondInputHint is null ? 1 : 2;
        var texts = arguments.Texts.ToList();

        if (texts.Count > wanted)
        {
            throw new UsageMistake(
                (wanted == 1 ? "This takes one text or file" : "This takes two texts or files")
                + $", not {texts.Count}. Put quotes around a text with spaces.");
        }

        // What is missing comes from the pipe. A tool that makes something new needs nothing, and a script
        // may still have use for what is in its pipe.
        if (texts.Count < wanted && terminal.Pipe is not null && tool.Again is null)
        {
            texts.Add(Arguments.Pipe);
        }

        if (texts.Count < wanted && tool.Again is null && !tool.RunsWhenAsked)
        {
            if (texts.Count > 0)
            {
                throw new UsageMistake("This needs two texts or files, and there is only one.");
            }

            terminal.Notes.Write(Help.Of(tool));
            return KitbeltCommand.WrongUsage;
        }

        if (texts.Count(text => text == Arguments.Pipe) is > 0 and var piped && (piped > 1 || terminal.Pipe is null))
        {
            throw new UsageMistake(piped > 1 ? "Only one text can come from the pipe." : "Nothing is piped in for -.");
        }

        var field = ReadField();

        // Read by the tool, so a file of any size fits.
        using var data = tool.TakesBytes && texts is [var only] ? OpenBytes(only) : null;
        var result = RunSafely(new TextInput(data is null && texts.Count > 0 ? ReadText(texts[0]) : "", field, arguments.Options)
        {
            Second = texts.Count > 1 ? ReadText(texts[1]) : "",
            Data = data,
            IsComplete = true,
        }, out var input);

        return Write(result, input.Text);
    }

    private int Write(TextResult result, string text)
    {
        if (_maybeFile is not null && (tool.TakesBytes || result.Problem is not null))
        {
            note($"There is no file {_maybeFile}, so this is about the text.");
        }

        if (result.Problem is { } problem)
        {
            note(problem.PlaceIn(tool, text) is { } place ? $"{place}: {problem.Message}" : problem.Message);
            return KitbeltCommand.No;
        }

        terminal.Output.Write(result.Text);

        if (result.Text.Length > 0 && !result.Text.EndsWith('\n'))
        {
            terminal.Output.Write('\n');
        }

        // In a script the notes would only be in the way, but a no needs a reason.
        if (result.Note is not null && (terminal.ShowsNotes || result.IsNo))
        {
            terminal.Output.Flush();
            note(result.Note);
        }

        return result.IsNo ? KitbeltCommand.No : KitbeltCommand.Yes;
    }

    /// <summary>A mistake in a tool is explained as in the app, instead of with pages of code.</summary>
    private TextResult RunSafely(TextInput given, out TextInput input)
    {
        input = given;

        try
        {
            return tool.Run(given);
        }
        catch (Exception mistake) when (mistake is not OutOfMemoryException)
        {
            return new TextResult("")
            {
                Problem = new($"{tool.Name} can't handle this. {mistake.Message}", 0) { IsAboutAll = true },
            };
        }
    }

    /// <summary>A key is long and secret, so it can also come from its file.</summary>
    private string ReadField()
    {
        if (arguments.Field is not { } typed || tool.Field is not { IsOftenFile: true })
        {
            return arguments.Field ?? "";
        }

        if (InputText.FileNamed(typed) is not { } file)
        {
            return typed.ReplaceLineEndings(" ");
        }

        if (file.Length > MaxField)
        {
            throw new InputMistake($"{file.Name} is too large for --{tool.Field.Id}.");
        }

        using var data = InputText.Open(file);

        // As when it is pasted into the app, where the field has only one line.
        return InputText.Read(data, file.Name).Trim().ReplaceLineEndings(" ");
    }

    /// <summary>Null when it is a text.</summary>
    private Stream? OpenBytes(string argument) =>
        argument == Arguments.Pipe ? terminal.Pipe
        : InputText.FileNamed(argument) is { } file ? InputText.Open(file)
        : null;

    private string ReadText(string argument)
    {
        if (argument == Arguments.Pipe)
        {
            return WithoutLastBreak(InputText.Read(terminal.Pipe!, "The input"));
        }

        if (InputText.FileNamed(argument) is { } file)
        {
            using var data = InputText.Open(file);
            return WithoutLastBreak(InputText.Read(data, file.Name));
        }

        _maybeFile ??= InputText.MayBeFile(argument) ? argument : null;
        return InputText.WithSimpleLines(argument);
    }

    /// <summary>echo and editors end the last line too, but nobody means that as a part of the text.</summary>
    private string WithoutLastBreak(string text) =>
        // Between two texts, it is a difference like any other.
        tool.SecondInputHint is null && text.EndsWith('\n') ? text[..^1] : text;
}
