namespace Kitbelt.Core;

/// <summary>
/// A tool that shows things and lets you do something with each one. All of them share one page, so a
/// new one only has to say where the rows come from.
/// </summary>
public sealed record ListTool : Tool
{
    /// <summary>
    /// Called again and again while the page is open, and never on the thread of the window. It gets
    /// the choice for every option of the tool, by option id.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string>, IReadOnlyList<ListSection>> Read { get; init; } = _ => [];

    /// <summary>
    /// For a list about what was typed, such as a path. It is called instead of <see cref="Read"/>, with the text and
    /// the options, and the rows aren't searched again. It is told to stop when the user types on.
    /// </summary>
    public Func<string, IReadOnlyDictionary<string, string>, CancellationToken, ListAnswer>? Answer { get; init; }

    /// <summary>Whether a file or folder can be dropped on the page, so that its path doesn't have to be typed.</summary>
    public bool TakesFiles { get; init; }

    /// <summary>What to search for, shown while nothing is typed.</summary>
    public required string SearchHint { get; init; }

    /// <summary>What to say when nothing fits what was typed.</summary>
    public Func<string, string> NothingFound { get; init; } = _ => "";

    /// <summary>For a list the user adds to. It gets a button next to the search.</summary>
    public EditAction? New { get; init; }

    /// <summary>Whether it needs the app, so that there is no command for it.</summary>
    public bool IsOnlyForApp { get; init; }

    /// <summary>
    /// For a tool that tells about news while its page isn't open. It gets the options, and returns what to
    /// ask again and again, or null when the user doesn't want to be told. What it returns is never called
    /// on the thread of the window.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string>, Func<Alert?>?>? Watch { get; init; }
}

/// <param name="Nothing">What to say when there are no rows.</param>
public sealed record ListAnswer(IReadOnlyList<ListSection> Sections, string Nothing);

/// <summary>Something that Windows shows in a corner of the screen.</summary>
public sealed record Alert(string Title, string Text);

/// <param name="Id">Stays the same when the list is read again.</param>
public sealed record ListSection(string Id, string Name, IReadOnlyList<ListRow> Rows)
{
    /// <summary>A short line next to the name.</summary>
    public string? Note { get; init; }
}

/// <param name="Id">Stays the same when the list is read again. No other row has it.</param>
public sealed record ListRow(string Id, string Name)
{
    /// <summary>The one thing people look for, such as a port. It stands out.</summary>
    public string? Mark { get; init; }

    /// <summary>A second line.</summary>
    public string? Detail { get; init; }

    /// <summary>A text that finds the row and isn't shown, such as all of a note.</summary>
    public string? FoundBy { get; init; }

    /// <summary>A short value at the end, such as a size.</summary>
    public string? Value { get; init; }

    /// <summary>Numbers that find the row as soon as their first digits are typed.</summary>
    public IReadOnlyList<int> Numbers { get; init; } = [];

    /// <summary>A number that finds the row only when all of it is typed.</summary>
    public int? ExactNumber { get; init; }

    /// <summary>What its button does.</summary>
    public RowAction? Main { get; init; }

    /// <summary>What its menu offers.</summary>
    public IReadOnlyList<RowAction> More { get; init; } = [];
}

/// <summary>Something to do with a row.</summary>
public abstract record RowAction(string Name);

public sealed record CopyAction(string Name, string Text) : RowAction(Name);

/// <summary>Puts something on the clipboard that isn't only a text, and pastes it into the app from before.</summary>
/// <param name="Put">Returns why that isn't possible, or null when it is done. Called on the thread of the window.</param>
public sealed record PutAction(string Name, Func<Task<string?>> Put) : RowAction(Name)
{
    /// <summary>Whether it is pasted too, and not only copied.</summary>
    public bool IsPasted { get; init; } = true;
}

/// <param name="Target">A folder, a file or a web address.</param>
public sealed record OpenAction(string Name, string Target) : RowAction(Name)
{
    /// <summary>
    /// Opens a folder. Without a \ at the end, Windows would rather start shop.bat than open the folder shop
    /// next to it.
    /// </summary>
    public static OpenAction ForFolder(string name, string folder) =>
        new(name, Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar);
}

/// <summary>Shows another list tool, with something typed into its search.</summary>
public sealed record ShowAction(string Name, string ToolId, string Search) : RowAction(Name);

/// <summary>Opens a window to write a text.</summary>
/// <param name="Start">What the window begins with. It is called when the window opens.</param>
public sealed record EditAction(string Name, Func<TextDraft> Start) : RowAction(Name);

/// <summary>A text with a name, while the user writes it.</summary>
/// <param name="Title">What the window is called.</param>
/// <param name="NameHint">What to say while there is no name.</param>
/// <param name="Save">Gets the name and the text. Returns why they can't be saved, or null when they are.</param>
public sealed record TextDraft(string Title, string Name, string NameHint, string Text, Func<string, string, string?> Save)
{
    /// <summary>What the text is when it is only one line, such as a command. The name then comes first.</summary>
    public string? LineName { get; init; }

    /// <summary>What the text is when it can have many lines.</summary>
    public string TextName { get; init; } = "Text";

    /// <summary>What to say while there is no text.</summary>
    public string TextHint { get; init; } = "";

    /// <summary>What the first box is, when it is something else than a name.</summary>
    public string NameTitle { get; init; } = "Name";

    /// <summary>What the button says, and what is said when it worked.</summary>
    public string SaveName { get; init; } = "Save";

    public string Done { get; init; } = "Saved.";

    /// <summary>Whether the user gives it a name. Without one, saving gets the name from the start.</summary>
    public bool CanBeNamed { get; init; } = true;
}

/// <summary>Anything else.</summary>
/// <param name="Run">Never called on the thread of the window.</param>
public sealed record DoAction(string Name, Func<ActionResult> Run) : RowAction(Name)
{
    /// <summary>What to ask before. Anything that can't be undone needs it.</summary>
    public ActionQuestion? Question { get; init; }
}

public sealed record ActionQuestion(string Title, string Message);

/// <param name="Message">What happened, in one sentence.</param>
public sealed record ActionResult(string Message, bool Worked)
{
    /// <summary>What can be done now instead. It is not asked about again.</summary>
    public DoAction? Next { get; init; }
}
