using System.Globalization;

namespace Kitbelt.Tools.Git;

/// <summary>What git status says, in the form it has for programs.</summary>
internal sealed record GitStatus
{
    /// <summary>Whether there is no commit yet.</summary>
    public bool IsEmpty { get; private set; }

    /// <summary>Null when no branch is checked out.</summary>
    public string? Branch { get; private set; }

    /// <summary>Whether the branch belongs to one on a server that is still there, as of the last fetch.</summary>
    public bool IsConnected { get; private set; }

    public int Ahead { get; private set; }

    public int Behind { get; private set; }

    public int Stashes { get; private set; }

    public int Changed { get; private set; }

    public int Conflicts { get; private set; }

    /// <param name="text">From git status --porcelain=v2 --branch --show-stash -z.</param>
    public static GitStatus Read(string text)
    {
        var status = new GitStatus();
        var isOldName = false;

        foreach (var entry in text.Split('\0'))
        {
            // After a renamed file comes the name it had, which can look like anything.
            if (isOldName)
            {
                isOldName = false;
                continue;
            }

            if (entry.StartsWith("# ", StringComparison.Ordinal))
            {
                status.ReadHeader(entry.Split(' '));
            }
            else if (entry.StartsWith("u ", StringComparison.Ordinal))
            {
                status.Conflicts++;
            }
            else if (entry.Length > 0)
            {
                status.Changed++;
                isOldName = entry.StartsWith("2 ", StringComparison.Ordinal);
            }
        }

        return status;
    }

    private void ReadHeader(string[] words)
    {
        switch (words)
        {
            case [_, "branch.oid", var commit]:
                IsEmpty = commit == "(initial)";
                break;
            case [_, "branch.head", var branch]:
                Branch = branch == "(detached)" ? null : branch;
                break;
            case [_, "branch.ab", var ahead, var behind]:
                // It is left out when the branch on the server is gone.
                IsConnected = true;
                Ahead = Number(ahead);
                Behind = Number(behind);
                break;
            case [_, "stash", var count]:
                Stashes = Number(count);
                break;
        }
    }

    private static int Number(string text) =>
        int.TryParse(text.AsSpan().TrimStart("+-"), CultureInfo.InvariantCulture, out var number) ? number : 0;
}
