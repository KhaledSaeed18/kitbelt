using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Git;

namespace Kitbelt.Tools.Tests;

public class GitOverviewToolTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly GitState Clean = new() { Branch = "main", HasRemote = true };

    [Fact]
    public void Only_what_needs_something_is_on_top() =>
        Assert.Equal(
            ["Needs you: shop, api", "Can't be read: old", "All done: wiki"],
            GitOverviewTool.List(
            [
                Answer("wiki", Clean with { ToPull = 2 }, 1),
                Answer("api", Clean with { Stashes = 1 }, 3),
                Answer("old", null, 1),
                Answer("shop", Clean with { Changed = 1 }, 2),
            ], Now).Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => row.Name))}"));

    [Fact]
    public void Says_what_is_left_to_do()
    {
        Assert.Equal("3 changed, 2 not pushed", Row(Clean with { Changed = 3, NotPushed = 2 }).Mark);
        Assert.Equal("merge not finished, 1 conflict", Row(Clean with { Unfinished = "merge", Conflicts = 1 }).Mark);
        Assert.Equal("1 commit on no branch, 2 stashes", Row(Clean with { Branch = null, Loose = 1, Stashes = 2 }).Mark);
        Assert.Equal("1 other branch not pushed", Row(Clean with { OtherBranches = ["fix"] }).Mark);
        Assert.Null(Row(Clean).Mark);
    }

    [Fact]
    public void Says_the_rest_below()
    {
        Assert.Equal(@"main in C:\code\shop", Row(Clean).Detail);
        Assert.Equal(@"main in C:\code\shop, only on this PC", Row(Clean with { HasRemote = false }).Detail);
        Assert.Equal(@"main in C:\code\shop, 4 to pull as of the last fetch", Row(Clean with { ToPull = 4 }).Detail);
        Assert.Equal(@"fix in C:\code\shop, this branch is only on this PC", Row(Clean with { Branch = "fix", NotPushed = 1, IsOnlyHere = true }).Detail);
        Assert.Equal(@"No branch in C:\code\shop", Row(Clean with { Branch = null }).Detail);
        Assert.Equal(@"main in C:\code\shop, also not pushed: a, b, c, d", Row(Clean with { OtherBranches = ["a", "b", "c", "d"] }).Detail);
        Assert.Equal(@"main in C:\code\shop, also not pushed: a, b, c and 2 more", Row(Clean with { OtherBranches = ["a", "b", "c", "d", "e"] }).Detail);
        Assert.Equal(@"Too old. C:\code\shop", GitOverviewTool.List([Answer("shop", null, 1)], Now)[0].Rows[0].Detail);
    }

    [Fact]
    public void The_menu_offers_only_what_there_is()
    {
        Assert.Equal(
            ["Open in the terminal", "Open its page on the web", "Copy the name of the branch", "Copy its path", "Show it in Projects"],
            Row(Clean with { WebPage = "https://github.com/someone/shop" }).More.Select(action => action.Name));
        Assert.Equal(
            ["Open in the terminal", "Copy its path", "Show it in Projects"],
            Row(Clean with { Branch = null }).More.Select(action => action.Name));
    }

    [Theory]
    [InlineData("https://github.com/someone/shop.git", "https://github.com/someone/shop")]
    [InlineData("https://name:secret@github.com/someone/shop", "https://github.com/someone/shop")]
    [InlineData("http://git.example.com:8080/shop.git/", "http://git.example.com:8080/shop")]
    [InlineData("git@github.com:someone/shop.git", "https://github.com/someone/shop")]
    [InlineData("ssh://git@git.example.com:2222/someone/shop.git", "https://git.example.com/someone/shop")]
    [InlineData("ssh://git@ssh.github.com:443/someone/shop.git", "https://github.com/someone/shop")]
    [InlineData("git@gitlab.com:group/sub/shop", "https://gitlab.com/group/sub/shop")]
    [InlineData("git@work:someone/shop.git", null)]
    [InlineData("git@ssh.dev.azure.com:v3/a/b/c", null)]
    [InlineData(@"C:\server\shop.git", null)]
    [InlineData("../shop.git", null)]
    [InlineData("file:///C:/server/shop.git", null)]
    [InlineData("ext::sh -c evil", null)]
    [InlineData("https://github.com", null)]
    [InlineData("", null)]
    public void Finds_the_web_page_of_a_server(string address, string? page) => Assert.Equal(page, RemoteAddress.ToWeb(address));

    [Fact]
    public void Takes_the_server_of_the_branch()
    {
        var settings = GitSettings.Read(string.Concat(
            "local\0remote.fork.url\nhttps://github.com/me/shop.git\0",
            "local\0remote.origin.url\nhttps://github.com/someone/shop.git\0",
            "local\0branch.fix.1.remote\nfork\0",
            "local\0branch.local.remote\n.\0",
            "local\0core.bare\0"));

        Assert.Equal("https://github.com/me/shop", settings.WebPage("fix.1"));
        Assert.Equal("https://github.com/someone/shop", settings.WebPage("main"));
        Assert.Equal("https://github.com/someone/shop", settings.WebPage("local"));
        Assert.Equal("https://github.com/someone/shop", settings.WebPage(null));
    }

    [Theory]
    [InlineData("git version 2.56.1.windows.1\n", false)]
    [InlineData("git version 2.35.0\n", false)]
    [InlineData("git version 2.34.1.windows.1\n", true)]
    [InlineData("something else", false)]
    public void Knows_a_version_that_is_too_old(string answer, bool isTooOld) => Assert.Equal(isTooOld, GitProgram.IsTooOld(answer));

    private static GitAnswer Answer(string name, GitState? state, int hoursAgo) =>
        new(new(new Project($@"C:\code\{name}"), Now.AddHours(-hoursAgo)), state, state is null ? "Too old." : null);

    private static ListRow Row(GitState state) => GitOverviewTool.List([Answer("shop", state, 1)], Now)[0].Rows[0];
}
