using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public sealed class ProjectFinderTests : IDisposable
{
    private readonly TemporaryFolder _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Finds_the_project_above_a_folder()
    {
        _home.Add("shop", ".git");
        var deep = _home.Add("shop", "src", "api");

        var project = Find(deep);

        Assert.Equal(Path.Combine(_home.Path, "shop"), project?.Folder);
        Assert.Equal("shop", project?.Name);
    }

    [Fact]
    public void Prefers_the_closest_project()
    {
        _home.Add("shop", ".git");
        _home.Add("shop", "tools", "seed", ".git");

        Assert.Equal("seed", Find(_home.Add("shop", "tools", "seed", "src"))?.Name);
    }

    [Fact]
    public void Knows_a_worktree_by_its_git_file()
    {
        var folder = _home.Add("shop-fix");
        File.WriteAllText(Path.Combine(folder, ".git"), "gitdir: ../shop/.git/worktrees/shop-fix");

        Assert.Equal("shop-fix", Find(folder)?.Name);
    }

    [Fact]
    public void Never_takes_the_home_folder_for_a_project()
    {
        _home.Add(".git");

        Assert.Null(Find(_home.Add("Downloads")));
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData("")]
    [InlineData(@"C:\this\folder\is\gone")]
    public void Finds_nothing_outside_of_projects(string folder) => Assert.Null(Find(folder));

    private Project? Find(string folder) => new ProjectFinder(_home.Path).Find(folder);
}
