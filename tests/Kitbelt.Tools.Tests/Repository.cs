using System.Diagnostics;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Git;

namespace Kitbelt.Tools.Tests;

/// <summary>A real repository, made with the installed Git, that is gone after the test.</summary>
internal sealed class Repository : IDisposable
{
    // Starting Git is slow, so what most tests begin with is made once and copied.
    private static readonly Lazy<string> Pushed = new(() =>
    {
        var made = new Repository();
        made.Commit("a.txt");
        made.GitIn(made._around, "init", "--quiet", "--template=", "--bare", "--initial-branch=main", made.Beside("server"));
        made.Git("remote", "add", "origin", "../server");
        made.Git("push", "--quiet", "--set-upstream", "origin", "main");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => made.Dispose();
        return made._around;
    });

    private readonly string _around = Directory.CreateTempSubdirectory("kitbelt-git-").FullName;

    /// <summary>An empty one.</summary>
    /// <param name="name">The name of its folder.</param>
    public Repository(string name = "shop")
    {
        Folder = Directory.CreateDirectory(Path.Combine(_around, name)).FullName;
        Git("init", "--quiet", "--template=", "--initial-branch=main");
    }

    private Repository(bool _) => Folder = Beside("shop");

    /// <summary>One with the file a.txt, which is committed and pushed to a server. The server is a folder here.</summary>
    public static Repository WithServer()
    {
        var copy = new Repository(true);

        foreach (var folder in Directory.EnumerateDirectories(Pushed.Value, "*", SearchOption.AllDirectories).Prepend(Pushed.Value))
        {
            var place = Directory.CreateDirectory(Path.Join(copy._around, folder[Pushed.Value.Length..])).FullName;

            foreach (var file in Directory.EnumerateFiles(folder))
            {
                File.Copy(file, Path.Combine(place, Path.GetFileName(file)));
            }
        }

        return copy;
    }

    public string Folder { get; }

    /// <summary>A place next to the repository.</summary>
    public string Beside(string name) => Path.Combine(_around, name);

    public void Write(string name, string text) => File.WriteAllText(Path.Combine(Folder, name), text);

    public void Commit(string name)
    {
        Write(name, name);
        Git("add", "--all");
        Git("commit", "--quiet", "-m", name);
    }

    /// <summary>Adds a line to its settings, as somebody could who hands the folder on.</summary>
    public void Set(string section, string line) =>
        File.AppendAllText(Path.Combine(Folder, ".git", "config"), $"[{section}]\n\t{line}\n");

    public void Git(params string[] arguments) => GitIn(Folder, arguments);

    /// <param name="fails">For what stops in the middle, such as a merge with conflicts.</param>
    public void GitIn(string folder, IReadOnlyList<string> arguments, bool fails = false)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // Not the settings of whoever runs the tests.
        start.Environment["GIT_CONFIG_GLOBAL"] = "NUL";
        start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        start.Environment["GIT_EDITOR"] = "true";

        foreach (var argument in (string[])["-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "protocol.file.allow=always", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0 != fails, $"git {string.Join(' ', arguments)}: {errors}{output.Result}");
    }

    public void GitIn(string folder, params string[] arguments) => GitIn(folder, arguments, fails: false);

    public GitAnswer Ask(string? folder = null) =>
        GitOverviewTool.Ask(GitProgram.Find()!, new(new Project(folder ?? Folder), null));

    public GitState State(string? folder = null)
    {
        var answer = Ask(folder);
        Assert.Null(answer.Problem);
        return answer.State!;
    }

    public void Dispose()
    {
        // Git writes its files so that nobody can delete them by accident.
        foreach (var file in Directory.EnumerateFiles(_around, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_around, recursive: true);
    }
}
