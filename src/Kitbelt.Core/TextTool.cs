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

    /// <summary>What to put into a second input as large as the first, for tools that need two texts.</summary>
    public string? SecondInputHint { get; init; }

    /// <summary>An extra input of one line, for tools that need one.</summary>
    public TextField? Field { get; init; }

    /// <summary>Whether it can take the bytes of a file as they are, which don't have to be text.</summary>
    public bool TakesBytes { get; init; }

    /// <summary>
    /// Whether it opens a file when the input is its path. A file that is dropped on another tool is read as text.
    /// </summary>
    public bool OpensFiles { get; init; }

    /// <summary>
    /// Whether it runs only when the user asks for it, because it may do more than show a result. It needs no
    /// input then.
    /// </summary>
    public bool RunsWhenAsked { get; init; }

    /// <summary>Whether long lines of the result scroll sideways instead of going on below.</summary>
    public bool KeepLines { get; init; }

    /// <summary>
    /// Whether a text that was pasted into search is clearly something for this tool. It is asked on the
    /// thread of the window, so it only takes a quick look.
    /// </summary>
    public Func<string, bool>? Fits { get; init; }

    /// <summary>Whether a text that fits belongs in the field, such as a pattern, and not in the input.</summary>
    public bool FitsInField { get; init; }

    /// <summary>
    /// For tools that make something new each time, such as ids: the name of a button that runs it again.
    /// </summary>
    public string? Again { get; init; }

    /// <summary>
    /// Whether the result is a secret, such as a password. What is copied stays out of the clipboard history of
    /// Windows then.
    /// </summary>
    public bool IsSecret { get; init; }
}

/// <param name="Id">A short name that never changes, for places without a page.</param>
/// <param name="Hint">What to put into it, shown while it is empty.</param>
public sealed record TextField(string Id, string Name, string Hint)
{
    /// <summary>Whether people have it in a file, such as a key.</summary>
    public bool IsOftenFile { get; init; }

    /// <summary>For a field that only some inputs need. The page shows it when the input is one of them.</summary>
    public Func<string, bool>? IsFor { get; init; }
}

/// <param name="Options">The choice for every option of the tool, by option id.</param>
public sealed record TextInput(string Text, string Field, IReadOnlyDictionary<string, string> Options)
{
    /// <summary>What is in the second input, for tools that have one.</summary>
    public string Second { get; init; } = "";

    /// <summary>Whether nothing more will be typed, so an empty text is meant to be empty.</summary>
    public bool IsComplete { get; init; }

    /// <summary>Says when nobody waits for the result anymore. Only a tool that can take long looks at it.</summary>
    public CancellationToken Stop { get; init; }

    /// <summary>The input as it came, in place of the text, for tools that take bytes.</summary>
    public Stream? Data { get; init; }
}

public sealed record TextResult(string Text)
{
    public static readonly TextResult Empty = new("");

    /// <summary>Three or four words about the result, such as how much was found. There isn't room for more.</summary>
    public string? Note { get; init; }

    /// <summary>What the page shows in place of the text, for a text with headings and lists. Copy takes the text.</summary>
    public IReadOnlyList<RichBlock>? Page { get; init; }

    /// <summary>The result as a picture, shown in place of the text. A terminal gets the text.</summary>
    public Picture? Picture { get; init; }

    /// <summary>The same as the bytes of an image file, for tools that only find one. The page reads it.</summary>
    public PictureBytes? PictureFile { get; init; }

    /// <summary>
    /// Whether the answer to what was asked is no, such as when nothing was found or a signature is wrong.
    /// Scripts need to know.
    /// </summary>
    public bool IsNo { get; init; }

    /// <summary>Why there is no result.</summary>
    public TextProblem? Problem { get; init; }
}

/// <param name="Ending">Of the file when it is saved, such as ".png".</param>
public sealed record PictureBytes(byte[] Bytes, string Ending);

/// <param name="Position">Where the mistake is, counted in characters from the start.</param>
/// <param name="InField">Whether it is in the field instead of the input.</param>
public sealed record TextProblem(string Message, int Position, bool InField = false)
{
    /// <summary>Whether it is about all of the text, such as a picture where text should be, and not one place.</summary>
    public bool IsAboutAll { get; init; }

    /// <summary>Where to look, such as "Line 2, character 5". Null when it is about all of the text.</summary>
    public string? PlaceIn(TextTool tool, string text)
    {
        if (IsAboutAll)
        {
            return null;
        }

        if (InField)
        {
            return $"{tool.Field!.Name}, character {Position + 1}";
        }

        var before = text.AsSpan(0, Math.Min(Position, text.Length));
        return $"Line {before.Count('\n') + 1}, character {before.Length - before.LastIndexOf('\n')}";
    }
}
