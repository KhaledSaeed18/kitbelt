using Kitbelt.Tools.Own;

namespace Kitbelt.Tools.Tests;

public class ToolJsonTests
{
    [Fact]
    public void A_name_and_a_command_are_enough()
    {
        var tool = ToolJson.Read("""{ "name": " Make a slug ", "run": "slug.js" }""");

        Assert.Equal(("Make a slug", "slug.js", false), (tool.Name, tool.Run, tool.IsLive));
        Assert.Empty(tool.Options);
    }

    [Fact]
    public void Everything_else_is_read_too_also_with_comments()
    {
        var tool = ToolJson.Read("""
            {
              // Mine
              "name": "Slug", "run": "node slug.js", "description": "Makes it short.", "hint": "A title",
              "live": true, "words": ["address"], "icon": "E8A5",
              "options": [{ "name": "Word separator", "choices": ["-", "_"] }],
            }
            """);

        Assert.Equal(("Makes it short", "A title", true, "\uE8A5"), (tool.Description, tool.Hint, tool.IsLive, tool.Icon));
        Assert.Equal(["address"], tool.Words);
        Assert.Equal(("word-separator", "Word separator"), (tool.Options[0].Id, tool.Options[0].Name));
        Assert.Equal(["-", "_"], tool.Options[0].Choices);
    }

    [Theory]
    [InlineData("", "line 1")]
    [InlineData("{\n\"name\": \"a\",\n\"run\": }", "line 3")]
    [InlineData("[]", "start with {")]
    [InlineData("{\"run\":\"a\"}", "\"name\" is missing")]
    [InlineData("{\"name\":\"a\",\"run\":\" \"}", "\"run\" is missing")]
    [InlineData("{\"name\":1,\"run\":\"a\"}", "text in quotes")]
    [InlineData("{\"name\":\"a\",\"runn\":\"b\"}", "\"runn\" isn't known")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\\nb\"}", "one line")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"live\":\"yes\"}", "true or false")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"icon\":\"star\"}", "a code")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"words\":\"b\"}", "list of texts")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":{}}", "has to be a list")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":[{\"choices\":[\"b\"]}]}", "no \"name\"")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":[{\"name\":\"b\",\"choices\":[]}]}", "at least one")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":[{\"name\":\"b\",\"choices\":[\"c\",\"C\"]}]}", "none twice")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":[{\"name\":\"Help\",\"choices\":[\"c\"]}]}", "one for help")]
    [InlineData("{\"name\":\"a\",\"run\":\"a\",\"options\":[{\"name\":\"??\",\"choices\":[\"c\"]}]}", "letters from a to z")]
    [InlineData("{\"name\":\"\\ud83d\",\"run\":\"a\"}", "can't be read")]
    public void A_mistake_is_explained(string text, string reason) =>
        Assert.Contains(reason, Assert.Throws<ToolJsonMistake>(() => ToolJson.Read(text)).Message);
}
