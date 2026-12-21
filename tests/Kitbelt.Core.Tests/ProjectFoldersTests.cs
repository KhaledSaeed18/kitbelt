using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public sealed class ProjectFoldersTests : IDisposable
{
    private readonly TemporaryFolder _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Finds_projects_up_to_four_folders_deep()
    {
        _home.Add("shop", ".git");
        _home.Add("Documents", "GitHub", "owner", "blog", ".git");
        _home.Add("Documents", "GitHub", "owner", "old", "wiki", ".git");
        File.WriteAllText(Path.Combine(_home.Add("shop-fix"), ".git"), "gitdir: ../shop/.git/worktrees/shop-fix");

        Assert.Equal(["blog", "shop", "shop-fix"], Names());
    }

    [Fact]
    public void Leaves_out_what_is_inside_a_project_or_out_of_sight()
    {
        _home.Add("shop", ".git");
        _home.Add("shop", "tools", "seed", ".git");
        _home.Add(".cache", "library", ".git");
        _home.Add("AppData", "library", ".git");
        _home.Add("node_modules", "library", ".git");
        _home.Add("hidden", "library", ".git");
        File.SetAttributes(Path.Combine(_home.Path, "hidden"), FileAttributes.Directory | FileAttributes.Hidden);

        Assert.Equal(["shop"], Names());
    }

    [Fact]
    public void Looks_past_a_home_folder_in_git()
    {
        _home.Add(".git");
        _home.Add("shop", ".git");

        Assert.Equal(["shop"], Names());
    }

    [Fact]
    public void Finds_a_project_once_when_places_overlap()
    {
        _home.Add("code", "shop", ".git");

        Assert.Single(ProjectFolders.Find("", [(_home.Path, 4), (Path.Combine(_home.Path, "CODE"), 4)]));
    }

    [Fact]
    public void Goes_on_when_a_place_is_missing() =>
        Assert.Empty(ProjectFolders.Find("", [(Path.Combine(_home.Path, "gone"), 4)]));

    [Fact]
    public void Knows_when_git_was_last_used()
    {
        var git = _home.Add("shop", ".git");
        var worktree = _home.Add("shop", ".git", "worktrees", "fix");
        var fix = _home.Add("shop-fix");
        File.WriteAllText(Path.Combine(fix, ".git"), "gitdir: ../shop/.git/worktrees/fix\n");
        Touch(Path.Combine(git, "HEAD"), 1);
        Touch(Path.Combine(git, "index"), 5);
        Touch(Path.Combine(worktree, "HEAD"), 3);

        Assert.Equal(Day(5), ProjectFolders.LastUsed(Path.Combine(_home.Path, "shop")));
        Assert.Equal(Day(3), ProjectFolders.LastUsed(fix));
    }

    [Theory]
    [InlineData("")]
    [InlineData("something else")]
    [InlineData("gitdir: ")]
    [InlineData("gitdir: \0|?*")]
    [InlineData("gitdir: C:\\gone\\nowhere")]
    public void Survives_a_broken_git_file(string text)
    {
        File.WriteAllText(Path.Combine(_home.Path, ".git"), text);

        Assert.Null(ProjectFolders.LastUsed(_home.Path));
    }

    private static DateTime Day(int day) => new(2026, 12, day, 0, 0, 0, DateTimeKind.Utc);

    private static void Touch(string file, int day)
    {
        File.WriteAllText(file, "");
        File.SetLastWriteTimeUtc(file, Day(day));
    }

    private IEnumerable<string> Names() =>
        ProjectFolders.Find(_home.Path, [(_home.Path, 4)]).Select(found => found.Project.Name).Order();
}
