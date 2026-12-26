using Kitbelt.Core;
using Kitbelt.Tools;

namespace Kitbelt.Cli.Tests;

public class KitbeltCommandTests
{
    [Theory]
    [InlineData]
    [InlineData("help")]
    [InlineData("HELP")]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("/?")]
    public void Lists_every_tool_that_works_here(params string[] typed)
    {
        var ran = Ran.With(typed);

        Assert.Equal(0, ran.Code);
        Assert.Empty(ran.Notes);
        Assert.All(
            ToolList.All,
            tool => Assert.Equal(tool is TextTool or ListTool { IsOnlyForApp: false }, ran.Output.Contains($"\n  {tool.Command} ")));
    }

    [Fact]
    public void Explains_every_tool_with_all_its_options() =>
        Assert.All(ToolList.All.Where(tool => tool is TextTool or ListTool { IsOnlyForApp: false }), tool =>
        {
            var ran = Ran.With(tool.Command, "--help");

            Assert.Equal(0, ran.Code);
            Assert.Equal(ran.Output, Ran.With("help", tool.Command).Output);
            Assert.All(tool.Options, option => Assert.Equal(!option.IsOnlyForApp, ran.Output.Contains($"--{option.Id} ")));
            Assert.All(
                tool.Options.Where(option => !option.IsOnlyForApp).SelectMany(option => option.Choices),
                choice => Assert.Contains(choice, ran.Output));
        });

    [Theory]
    [InlineData("guid", "Did you mean uuid?")]
    [InlineData("diff", "Did you mean compare?")]
    [InlineData("hashes", "Did you mean hash?")]
    [InlineData("color-picker", "Color picker only works in the app.")]
    [InlineData("clipboard", "Clipboard history only works in the app.")]
    [InlineData("xyzzy", "lists them all")]
    [InlineData("--json", "Did you mean json")]
    public void Helps_when_a_tool_is_not_known(string typed, string help)
    {
        var ran = Ran.With(typed);

        Assert.Equal(2, ran.Code);
        Assert.Empty(ran.Output);
        Assert.Contains(help, ran.Notes);
    }

    [Theory]
    [InlineData("There is no option --colour", "json", "{}", "--colour", "red")]
    [InlineData("There is no option --alert", "sessions", "--alert", "Never")]
    [InlineData("There is no option -i", "json", "{}", "-i")]
    [InlineData("--indent needs one of these", "json", "{}", "--indent")]
    [InlineData("--path needs something behind it", "json", "{}", "--path")]
    [InlineData("--indent has no choice \"9\"", "json", "{}", "--indent=9")]
    [InlineData("This takes one text or file, not 2", "dates", "tomorrow", "15:00")]
    [InlineData("This needs two texts or files", "compare", "a")]
    [InlineData("Nothing is piped in", "json", "-")]
    public void Explains_a_command_that_was_typed_wrong(string message, params string[] typed)
    {
        var ran = Ran.With(typed);

        Assert.Equal(2, ran.Code);
        Assert.Empty(ran.Output);
        Assert.StartsWith($"kitbelt {typed[0]}: {message}", ran.Notes);
    }

    [Fact]
    public void Shows_how_a_tool_is_used_when_it_gets_nothing()
    {
        var ran = Ran.With("json");

        Assert.Equal(2, ran.Code);
        Assert.Empty(ran.Output);
        Assert.Contains("--indent", ran.Notes);
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("-v")]
    [InlineData("-V")]
    public void Tells_its_version(string typed) => Assert.Matches(@"^kitbelt \d+\.\d+\.\d+", Ran.With(typed).Output);

    [Fact]
    public void A_new_text_tool_works_without_anything_else()
    {
        var shout = new TextTool
        {
            Id = "shout",
            Name = "Shout",
            Description = "Make a text loud",
            Group = ToolGroups.Text,
            Icon = "\uE8A5",
            InputHint = "Type anything",
            Options = [new("end", "End with", "Nothing", "One !")],
            Run = input => new TextResult(input.Text.ToUpperInvariant() + (input.Options["end"] == "One !" ? "!" : "")),
        };

        Assert.Equal("HI!\n", Ran.Command(["shout", "hi", "--end", "one"], tools: [shout]).Output);
        Assert.Contains("Make a text loud", Ran.Command([], tools: [shout]).Output);
    }

    [Fact]
    public void A_tool_that_fails_is_explained()
    {
        var broken = new TextTool
        {
            Id = "broken",
            Name = "Broken",
            Description = "Never works",
            Group = ToolGroups.Text,
            Icon = "\uE8A5",
            InputHint = "Anything",
            Run = _ => throw new InvalidOperationException("Too bad."),
        };
        var ran = Ran.Command(["broken", "a"], tools: [broken]);

        Assert.Equal(1, ran.Code);
        Assert.Equal("kitbelt broken: Broken can't handle this. Too bad.\n", ran.Notes);
    }
}
