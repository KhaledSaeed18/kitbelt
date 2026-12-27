using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using Kitbelt.Core;

namespace Kitbelt.Tools.Admin;

/// <summary>
/// A change for the whole PC. Kitbelt itself never runs as administrator. It starts itself once more for that one
/// change, Windows asks the user, and the second Kitbelt ends right after.
/// </summary>
public static class AdminChange
{
    /// <summary>With it as its first word, Kitbelt makes a change and shows no window.</summary>
    public const string Option = "--change";

    private const int Done = 0;
    private const int Failed = 1;
    private const int Outdated = 2;

    /// <summary>What to say when the thing to change isn't what the user saw.</summary>
    internal const string OutdatedMessage = "It was changed somewhere else in the meantime. Look at it again.";

    /// <summary>All changes there are. Each one gets its words, and returns false when what it should change is another by now.</summary>
    private static readonly Dictionary<string, Func<IReadOnlyList<string>, bool>> Kinds = new()
    {
        [Variables.VariableStore.Change] = Variables.VariableStore.ChangeForAll,
        [Hosts.HostsFile.Change] = Hosts.HostsFile.ChangeForAll,
        [Startup.StartupSwitch.Change] = Startup.StartupSwitch.ChangeForAll,
    };

    /// <summary>For the second Kitbelt.</summary>
    /// <returns>The number it ends with.</returns>
    public static int Do(IReadOnlyList<string> words)
    {
        try
        {
            return words.Count > 0 && Kinds.TryGetValue(words[0], out var change) ? change([.. words.Skip(1)]) ? Done : Outdated : Failed;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or FormatException)
        {
            return Failed;
        }
    }

    /// <summary>Asks Windows for it, and waits until it is done. Never call it on the thread of the window.</summary>
    /// <returns>Why it didn't work, or null.</returns>
    internal static string? Ask(string kind, params IReadOnlyList<string> words)
    {
        const int refused = 1223;

        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };

        foreach (var word in (string[])[Option, kind, .. words])
        {
            start.ArgumentList.Add(word);
        }

        try
        {
            using var process = Process.Start(start);
            process!.WaitForExit();

            return process.ExitCode switch
            {
                Done => null,
                Outdated => OutdatedMessage,
                _ => "Windows didn't allow the change, also not as administrator.",
            };
        }
        catch (Win32Exception problem) when (problem.NativeErrorCode == refused)
        {
            return "Nothing was changed, because that needs an administrator.";
        }
        catch (Win32Exception problem)
        {
            return $"Nothing was changed. {problem.Message}";
        }
    }

    internal static ActionResult Result(string? problem, string done, DoAction? undo = null) =>
        problem is null ? new(done, Worked: true) { Next = undo } : new(problem, Worked: false);
}
