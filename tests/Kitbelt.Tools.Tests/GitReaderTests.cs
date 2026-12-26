namespace Kitbelt.Tools.Tests;

public class GitReaderTests
{
    [Fact]
    public void A_new_repository_without_a_commit_only_has_its_files()
    {
        using var shop = new Repository();
        Assert.False(shop.State().NeedsYou);

        shop.Write("a.txt", "a");
        shop.Set("remote \"origin\"", "url = https://github.com/someone/shop.git");
        var state = shop.State();

        Assert.Equal(("main", 1, 0), (state.Branch, state.Changed, state.NotPushed));
    }

    [Fact]
    public void Without_a_server_nothing_waits_to_be_pushed()
    {
        using var shop = new Repository();
        shop.Commit("a.txt");
        var state = shop.State();

        Assert.False(state.HasRemote);
        Assert.False(state.NeedsYou);
    }

    [Fact]
    public void Counts_changed_files_and_commits_that_are_not_pushed()
    {
        using var shop = Repository.WithServer();
        Assert.False(shop.State().NeedsYou);

        shop.Commit("b.txt");
        shop.Commit("c.txt");
        shop.Git("mv", "a.txt", "renamed.txt");
        shop.Write("b.txt", "changed");
        shop.Write("new ü.txt", "new");
        var state = shop.State();

        Assert.Equal((3, 2, false), (state.Changed, state.NotPushed, state.IsOnlyHere));
    }

    [Fact]
    public void Tells_what_can_be_pulled_without_going_online()
    {
        using var shop = Repository.WithServer();
        shop.Commit("b.txt");
        shop.Git("push", "--quiet");
        shop.Git("reset", "--quiet", "--hard", "HEAD~1");
        var state = shop.State();

        Assert.Equal(1, state.ToPull);
        Assert.False(state.NeedsYou);
    }

    [Fact]
    public void Finds_branches_that_are_nowhere_else()
    {
        using var shop = Repository.WithServer();
        shop.Git("switch", "--quiet", "--create", "merged");
        shop.Git("switch", "--quiet", "--create", "fix/log.in");
        shop.Commit("b.txt");
        var there = shop.State();
        shop.Git("switch", "--quiet", "main");
        var elsewhere = shop.State();

        Assert.Equal(("fix/log.in", 1, true), (there.Branch, there.NotPushed, there.IsOnlyHere));
        Assert.Empty(there.OtherBranches);
        Assert.Equal(0, elsewhere.NotPushed);
        Assert.Equal(["fix/log.in"], elsewhere.OtherBranches);
    }

    [Fact]
    public void A_branch_that_was_merged_and_deleted_on_the_server_is_done()
    {
        using var shop = Repository.WithServer();
        shop.Git("switch", "--quiet", "--create", "fix");
        shop.Commit("b.txt");
        shop.Git("push", "--quiet", "--set-upstream", "origin", "fix");
        shop.Git("push", "--quiet", "origin", "fix:main");
        shop.Git("push", "--quiet", "origin", "--delete", "fix");

        Assert.False(shop.State().NeedsYou);
    }

    [Fact]
    public void Counts_stashes_and_commits_on_no_branch()
    {
        using var shop = new Repository();
        shop.Commit("a.txt");
        shop.Write("a.txt", "changed");
        shop.Git("stash", "--quiet");
        shop.Git("switch", "--quiet", "--detach");
        shop.Commit("b.txt");
        var state = shop.State();

        Assert.Equal((null, 1, 1), (state.Branch, state.Stashes, state.Loose));
    }

    [Theory]
    [InlineData("merge")]
    [InlineData("rebase")]
    [InlineData("cherry-pick")]
    public void Notices_what_was_started_and_not_finished(string what)
    {
        using var shop = new Repository();
        shop.Commit("a.txt");
        shop.Git("switch", "--quiet", "--create", "fix");
        shop.Write("a.txt", "one");
        shop.Git("commit", "--quiet", "--all", "-m", "one");
        shop.Git("switch", "--quiet", "main");
        shop.Write("a.txt", "two");
        shop.Git("commit", "--quiet", "--all", "-m", "two");
        shop.GitIn(shop.Folder, [what, "fix"], fails: true);
        var state = shop.State();

        Assert.Equal((what, 1, 0), (state.Unfinished, state.Conflicts, state.Loose));
        Assert.Equal("main", state.Branch);
    }

    [Fact]
    public void A_worktree_shows_only_what_is_its_own()
    {
        using var shop = Repository.WithServer();
        shop.Write("a.txt", "changed");
        shop.Git("stash", "--quiet");
        shop.Git("worktree", "add", "--quiet", "-b", "fix", shop.Beside("extra"));
        shop.GitIn(shop.Beside("extra"), "commit", "--quiet", "--allow-empty", "-m", "fix");
        shop.Git("switch", "--quiet", "--create", "other");
        shop.Commit("b.txt");
        var extra = shop.State(shop.Beside("extra"));
        var main = shop.State();

        Assert.Equal(("fix", 1, 0), (extra.Branch, extra.NotPushed, extra.Stashes));
        Assert.Empty(extra.OtherBranches);
        Assert.Equal(["fix"], main.OtherBranches);
        Assert.Equal(1, main.Stashes);
    }

    [Fact]
    public void Works_in_a_folder_with_unusual_letters()
    {
        using var shop = new Repository("my shop; ü & 'co' (1)");
        shop.Write("a.txt", "a");

        Assert.Equal(1, shop.State().Changed);
    }

    [Fact]
    public void Says_why_a_repository_cannot_be_read()
    {
        using var shop = new Repository();
        var broken = Path.Combine(shop.Folder, "broken");
        Directory.CreateDirectory(Path.Combine(broken, ".git"));

        // Not the state of the repository around it.
        Assert.Equal("Git doesn't take it for a repository.", shop.Ask(broken).Problem);
        Assert.NotNull(shop.Ask(shop.Beside("gone")).Problem);

        shop.Write(Path.Combine(".git", "config"), "[core\n");
        Assert.StartsWith("Git says: ", shop.Ask().Problem);
    }
}
