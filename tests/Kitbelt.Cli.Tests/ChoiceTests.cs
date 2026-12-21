using Kitbelt.Core;
using Kitbelt.Tools;

namespace Kitbelt.Cli.Tests;

public class ChoiceTests
{
    [Theory]
    [InlineData("json", "indent", "4", "4 spaces")]
    [InlineData("json", "indent", "TABS", "Tabs")]
    [InlineData("json", "order", "sort", "Sort from A to Z")]
    [InlineData("uuid", "kind", "7", "UUID version 7, sorted by time")]
    [InlineData("uuid", "kind", "ulid", "ULID, sorted by time")]
    [InlineData("hash", "show", "sha256", "SHA-256")]
    [InlineData("hash", "show", "sha-256", "SHA-256")]
    [InlineData("hash", "show", "sha3-256", "SHA3-256")]
    [InlineData("hash", "box", "key", "A key for HMAC")]
    [InlineData("url", "spaces", "+", "+, as forms send them")]
    [InlineData("url", "spaces", "%20", "%20")]
    [InlineData("base64", "packing", "pack", "Pack before encoding")]
    [InlineData("dates", "form", "utc", "UTC")]
    public void Part_of_a_choice_is_enough(string command, string option, string typed, string choice) =>
        Assert.Equal(choice, Choice.Find(OptionOf(command, option), typed));

    [Theory]
    [InlineData("spaces", "fits more than one")]
    [InlineData("8", "has no choice")]
    [InlineData("", "has no choice")]
    [InlineData("?", "has no choice")]
    public void Anything_else_lists_what_there_is(string typed, string message)
    {
        var mistake = Assert.Throws<UsageMistake>(() => Choice.Find(OptionOf("json", "indent"), typed));

        Assert.Contains(message, mistake.Message);
        Assert.Contains("\n  4 spaces", mistake.Message);
    }

    [Fact]
    public void Every_choice_can_be_typed_in_full() =>
        Assert.All(
            ToolList.All.SelectMany(tool => tool.Options),
            option => Assert.All(option.Choices, choice => Assert.Equal(choice, Choice.Find(option, choice.ToUpperInvariant()))));

    private static ToolOption OptionOf(string command, string option) =>
        ToolList.All.First(tool => tool.Command == command).Options.First(known => known.Id == option);
}
