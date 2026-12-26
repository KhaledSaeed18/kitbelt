using System.Diagnostics;
using System.Globalization;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Git;

/// <summary>What Git said when it didn't answer.</summary>
internal sealed class GitProblem(string message) : Exception(message);

/// <summary>
/// Asks the installed Git about a repository. A repository can come from somebody else, and its settings can name
/// programs, so Git gets told to start none of them, to stay offline and to write nothing.
/// </summary>
internal sealed class GitProgram(string path)
{
    // It tells about stashes together with everything else since January 2022.
    public static readonly Version Oldest = new(2, 35);

    /// <summary>Null when Git isn't installed.</summary>
    public static GitProgram? Find() => ProgramFile.Find("git.exe") is { } path ? new(path) : null;

    public bool IsTooOld()
    {
        try
        {
            return IsTooOld(Ask(Path.GetTempPath(), DateTime.UtcNow.AddSeconds(5), [], "version"));
        }
        catch (GitProblem)
        {
            return false;
        }
    }

    /// <param name="answer">Such as "git version 2.56.1.windows.1".</param>
    internal static bool IsTooOld(string answer) =>
        answer.Split(' ', '\n') is [_, _, var number, ..]
        && number.Split('.') is [var major, var minor, ..]
        && Version.TryParse($"{major}.{minor}", out var version)
        && version < Oldest;

    /// <param name="until">When to give up, in UTC.</param>
    /// <param name="settings">Settings that count more than those of the repository.</param>
    /// <exception cref="GitProblem">It takes too long, or there is no answer.</exception>
    public string Ask(
        string folder, DateTime until, IReadOnlyList<(string Name, string Value)> settings, params IReadOnlyList<string> question)
    {
        var start = new ProcessStartInfo(path)
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var argument in (string[])["--no-optional-locks", "--no-pager", "-c", "core.fsmonitor=false", .. question])
        {
            start.ArgumentList.Add(argument);
        }

        // Started by Git itself, such as in a hook, Kitbelt would otherwise look at that one repository only.
        foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            start.Environment.Remove(name);
        }

        start.Environment["LC_ALL"] = "C";
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";

        // A repository can leave out files and get them when they are needed. Here nothing is worth going online for.
        start.Environment["GIT_NO_LAZY_FETCH"] = "1";
        start.Environment["GIT_ALLOW_PROTOCOL"] = "none";

        // Without it, a broken repository would answer for the one around it.
        if (Path.GetDirectoryName(folder) is { } above)
        {
            start.Environment["GIT_CEILING_DIRECTORIES"] = above;
        }

        // Written this way, a name can have any sign in it.
        start.Environment["GIT_CONFIG_COUNT"] = settings.Count.ToString(CultureInfo.InvariantCulture);

        for (var i = 0; i < settings.Count; i++)
        {
            start.Environment[string.Create(CultureInfo.InvariantCulture, $"GIT_CONFIG_KEY_{i}")] = settings[i].Name;
            start.Environment[string.Create(CultureInfo.InvariantCulture, $"GIT_CONFIG_VALUE_{i}")] = settings[i].Value;
        }

        using var process = Process.Start(start) ?? throw new GitProblem("Git didn't start.");
        process.StandardInput.Close();

        var output = OwnThread.Run(process.StandardOutput.ReadToEnd);
        var errors = OwnThread.Run(process.StandardError.ReadToEnd);
        var left = until - DateTime.UtcNow;

        if (!Task.WaitAll([output, errors], left > TimeSpan.Zero ? left : TimeSpan.Zero))
        {
            process.Kill(entireProcessTree: true);
            throw new GitProblem("Git took too long.");
        }

        process.WaitForExit();
        return process.ExitCode == 0 ? output.Result : throw new GitProblem(Explain(errors.Result));
    }

    private static string Explain(string errors)
    {
        if (errors.Contains("dubious ownership", StringComparison.Ordinal))
        {
            return "Git doesn't read it, because its folder belongs to another user.";
        }

        if (errors.Contains("not a git repository", StringComparison.Ordinal))
        {
            return "Git doesn't take it for a repository.";
        }

        var line = errors.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith("fatal: ", StringComparison.Ordinal));
        return line is null ? "Git gave no answer." : $"Git says: {line["fatal: ".Length..]}";
    }
}
