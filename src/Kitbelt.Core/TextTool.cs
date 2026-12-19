namespace Kitbelt.Core;

/// <summary>
/// A tool that turns one text into another. All of them share one page, so a new one only has to
/// provide the function.
/// </summary>
public sealed record TextTool : Tool
{
    /// <summary>Called again after every change, and never on the thread of the window.</summary>
    public required Func<TextInput, TextResult> Run { get; init; }

    /// <summary>What to put into the input, shown while it is empty.</summary>
    public required string InputHint { get; init; }

    /// <summary>A second input of one line, for tools that need one.</summary>
    public TextField? Field { get; init; }

    public IReadOnlyList<ToolOption> Options { get; init; } = [];

    /// <summary>Whether long lines of the result scroll sideways instead of going on below.</summary>
    public bool KeepLines { get; init; }
}

/// <param name="Hint">What to put into it, shown while it is empty.</param>
public sealed record TextField(string Name, string Hint);

/// <summary>Something the user can choose for a tool. The first choice is the default.</summary>
/// <param name="Id">Its name in the settings file.</param>
/// <param name="Choices">They are shown and saved as they are written here.</param>
public sealed record ToolOption(string Id, string Name, params IReadOnlyList<string> Choices);

/// <param name="Options">The choice for every option of the tool, by option id.</param>
public sealed record TextInput(string Text, string Field, IReadOnlyDictionary<string, string> Options);

public sealed record TextResult(string Text)
{
    public static readonly TextResult Empty = new("");

    /// <summary>Three or four words about the result, such as how much was found. There isn't room for more.</summary>
    public string? Note { get; init; }

    /// <summary>Why there is no result.</summary>
    public TextProblem? Problem { get; init; }
}

/// <param name="Position">Where the mistake is, counted in characters from the start.</param>
/// <param name="InField">Whether it is in the field instead of the input.</param>
public sealed record TextProblem(string Message, int Position, bool InField = false);
