namespace Kitbelt.Core;

/// <summary>A tool that gives files other names. It shows them first, and can take the last time back.</summary>
public sealed record RenameTool : Tool
{
    /// <summary>What it takes, shown while there are no files.</summary>
    public required string Hint { get; init; }

    /// <summary>What to look for in the names.</summary>
    public required TextField Find { get; init; }

    /// <summary>What to put in its place.</summary>
    public required TextField Replace { get; init; }

    /// <summary>How the second box works, in a few sentences.</summary>
    public required string About { get; init; }

    /// <summary>The files that dropped or chosen paths stand for, in the order they are numbered in.</summary>
    public required Func<IReadOnlyList<string>, IReadOnlyList<string>> FilesIn { get; init; }

    /// <summary>What would happen. It changes nothing.</summary>
    public required Func<RenameInput, RenamePlan> Plan { get; init; }

    /// <summary>Does it for all files, or for none of them when one can't be renamed.</summary>
    public required Func<IReadOnlyList<NewName>, RenameResult> Run { get; init; }
}

/// <param name="Files">Full paths.</param>
/// <param name="Options">The choice for every option of the tool, by option id.</param>
public sealed record RenameInput(
    IReadOnlyList<string> Files, string Find, string Replace, IReadOnlyDictionary<string, string> Options);

/// <param name="Names">One for each file, in the same order.</param>
public sealed record RenamePlan(IReadOnlyList<NewName> Names)
{
    /// <summary>What is wrong with what was typed.</summary>
    public string? Problem { get; init; }

    public int Changed => Names.Count(name => name.IsChanged);

    public int Wrong => Names.Count(name => name.Problem is not null);

    public bool CanRun => Problem is null && Changed > 0 && Wrong == 0;
}

/// <param name="Path">Where the file is now.</param>
/// <param name="Name">What it will be called, without the folder.</param>
public sealed record NewName(string Path, string Name)
{
    /// <summary>Why it can't be called that.</summary>
    public string? Problem { get; init; }

    public string OldName => System.IO.Path.GetFileName(Path);

    public string NewPath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, Name);

    /// <summary>Another case of the letters is another name too.</summary>
    public bool IsChanged => !string.Equals(OldName, Name, StringComparison.Ordinal);

    /// <summary>What a screen reader says for it in a list.</summary>
    public override string ToString() =>
        Problem is not null ? $"{OldName}, {Name}: {Problem}" : IsChanged ? $"{OldName} becomes {Name}" : $"{OldName} stays";
}

/// <param name="Problem">Why nothing was renamed, or null when everything was.</param>
/// <param name="Undo">What gives the files their old names back.</param>
public sealed record RenameResult(string? Problem, IReadOnlyList<NewName> Undo);
