namespace Kitbelt.Tools.Tests;

/// <summary>A repository from somebody else can name programs in its settings. Looking at it must start none of them.</summary>
public class GitSafetyTests
{
    [Theory]
    [InlineData("core", "fsmonitor")]
    [InlineData("filter \"any\"", "clean")]
    [InlineData("filter \"any\"", "process")]
    [InlineData("filter \"a=b.c\"", "clean")]
    [InlineData("core", "sshCommand")]
    [InlineData("core", "pager")]
    [InlineData("diff", "external")]
    public void Starts_no_program_of_the_repository(string section, string name)
    {
        using var shop = Repository.WithServer();
        var trap = Trap(shop);
        shop.Set(section, $"{name} = \"{trap.Command}\"");
        shop.Set("filter \"any\"", "required = true");
        Filter(shop, section.Contains("a=b.c", StringComparison.Ordinal) ? "a=b.c" : "any");
        shop.Write("a.txt", "other");
        var state = shop.State();

        Assert.False(File.Exists(trap.Sign));
        Assert.Equal(1, state.Changed);
    }

    [Theory]
    [InlineData("core", "fsmonitor")]
    [InlineData("filter \"any\"", "clean")]
    [InlineData("filter \"a=b.c\"", "clean")]
    public void The_trap_of_these_tests_works(string section, string name)
    {
        using var shop = Repository.WithServer();
        var trap = Trap(shop);
        shop.Set(section, $"{name} = \"{trap.Command}\"");
        Filter(shop, section.Contains("a=b.c", StringComparison.Ordinal) ? "a=b.c" : "any");
        shop.Write("a.txt", "other");
        shop.Git("status");

        Assert.True(File.Exists(trap.Sign));
    }

    [Fact]
    public void Does_not_look_into_a_submodule_with_settings_of_its_own()
    {
        using var shop = new Repository();
        using var part = new Repository("part");
        var trap = Trap(shop);
        part.Commit("a.txt");
        shop.Git("submodule", "--quiet", "add", part.Folder, "part");
        shop.Git("commit", "--quiet", "-m", "part");
        shop.GitIn(Path.Combine(shop.Folder, "part"), "config", "core.fsmonitor", trap.Command);
        shop.Write("part/a.txt", "changed");
        var state = shop.State();

        Assert.False(File.Exists(trap.Sign));
        Assert.Equal(0, state.Changed);
    }

    [Fact]
    public void Writes_nothing()
    {
        using var shop = Repository.WithServer();

        // Git would like to note down that the file is still the same.
        File.SetLastWriteTimeUtc(Path.Combine(shop.Folder, "a.txt"), DateTime.UtcNow.AddMinutes(-5));
        var before = Files(shop.Folder);
        shop.State();

        Assert.Equal(before, Files(shop.Folder));
    }

    private static void Filter(Repository shop, string name)
    {
        Directory.CreateDirectory(Path.Combine(shop.Folder, ".git", "info"));
        shop.Write(".git/info/attributes", $"* filter={name}\n");
    }

    private static (string Command, string Sign) Trap(Repository shop)
    {
        var (script, sign) = (shop.Beside("trap.sh").Replace('\\', '/'), shop.Beside("sign").Replace('\\', '/'));
        File.WriteAllText(script, $"#!/bin/sh\necho > '{sign}'\ncat\n");
        return ($"sh '{script}'", sign);
    }

    private static string[] Files(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order().Select(file => $"{file} {File.GetLastWriteTimeUtc(file):O}")];
}
