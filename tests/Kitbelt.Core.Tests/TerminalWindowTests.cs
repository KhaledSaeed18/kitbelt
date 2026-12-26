using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class TerminalWindowTests
{
    private static readonly string Prompt = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public void Gives_each_command_a_tab() =>
        Assert.Equal(
            ["new-tab", "-d", @"C:\shop", Prompt, "/s", "/k", "npm start", ";", "new-tab", "-d", @"C:\shop", Prompt, "/s", "/k", "\"a b\" c"],
            TerminalWindow.Tabs(@"C:\shop", ["npm start", "\"a b\" c"]));

    [Fact]
    public void Keeps_a_semicolon_that_is_meant() =>
        Assert.Equal(
            ["new-tab", "-d", @"C:\a\;b", Prompt, "/s", "/k", @"echo a\;b"],
            TerminalWindow.Tabs(@"C:\a;b", ["echo a;b"]));

    [Fact]
    public void Says_when_the_folder_is_gone() =>
        Assert.Contains("There is no folder", TerminalWindow.Run(@"C:\no such folder", ["echo a"]));
}
