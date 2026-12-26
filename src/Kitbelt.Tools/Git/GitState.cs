namespace Kitbelt.Tools.Git;

/// <summary>What is going on in a repository, as far as it can be known without going online.</summary>
internal sealed record GitState
{
    /// <summary>Null when no branch is checked out.</summary>
    public string? Branch { get; init; }

    /// <summary>Files that aren't committed. A new folder counts as one.</summary>
    public int Changed { get; init; }

    public int Conflicts { get; init; }

    /// <summary>Commits of the branch that are only on this PC. Always 0 when there is nowhere to push them.</summary>
    public int NotPushed { get; init; }

    /// <summary>Whether the branch isn't connected to one on a server.</summary>
    public bool IsOnlyHere { get; init; }

    public bool HasRemote { get; init; }

    /// <summary>Commits that somebody else pushed, as of the last fetch.</summary>
    public int ToPull { get; init; }

    /// <summary>Commits that belong to no branch, so Git deletes them some day.</summary>
    public int Loose { get; init; }

    /// <summary>Other branches with commits that are nowhere else.</summary>
    public IReadOnlyList<string> OtherBranches { get; init; } = [];

    public int Stashes { get; init; }

    /// <summary>Such as "merge", when one was started and not finished.</summary>
    public string? Unfinished { get; init; }

    /// <summary>The page of the repository on the web.</summary>
    public string? WebPage { get; init; }

    public bool NeedsYou =>
        Changed + Conflicts + NotPushed + Loose + OtherBranches.Count + Stashes > 0 || Unfinished is not null;
}
