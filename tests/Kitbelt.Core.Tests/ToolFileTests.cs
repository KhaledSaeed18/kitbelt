using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public sealed class ToolFileTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Reads_every_part_of_a_tool()
    {
        var tool = Assert.Single(Read("""
            [{ "id": "dice", "name": "Dice", "description": "Roll some dice", "group": "everyday",
               "section": "Games", "icon": "E8A5", "otherWords": ["roll"] }]
            """));

        Assert.Equal("dice", tool.Id);
        Assert.Equal("Dice", tool.Name);
        Assert.Equal("Roll some dice", tool.Description);
        Assert.Equal(ToolGroups.Everyday, tool.Group);
        Assert.Equal("Games", tool.Section);
        Assert.Equal("\uE8A5", tool.Icon);
        Assert.Equal(["roll"], tool.OtherWords);
    }

    [Fact]
    public void A_tool_can_do_without_other_words()
    {
        var tool = Assert.Single(Read("""
            [{ "id": "dice", "name": "Dice", "description": "Roll some dice", "group": "everyday", "icon": "E8A5" }]
            """));

        Assert.Empty(tool.OtherWords);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[null]")]
    [InlineData("""[{ "id": "dice", "name": null, "description": "", "group": "everyday", "icon": "E8A5" }]""")]
    [InlineData("""[{ "id": "dice" }]""")]
    [InlineData("""[{ "id": "dice", "name": "Dice", "description": "", "group": "attic", "icon": "E8A5" }]""")]
    [InlineData("""[{ "id": "dice", "name": "Dice", "description": "", "group": "everyday", "icon": "dice" }]""")]
    public void Explains_a_file_it_cannot_use(string content) =>
        Assert.NotEmpty(Assert.Throws<ToolFileException>(() => Read(content)).Message);

    [Fact]
    public void Leaves_out_other_words_that_are_null() =>
        Assert.Equal(["roll"], Assert.Single(Read("""
            [{ "id": "dice", "name": "Dice", "description": "", "group": "everyday", "icon": "E8A5",
               "otherWords": [null, "roll"] }]
            """)).OtherWords);

    [Fact]
    public void Explains_a_missing_file() =>
        Assert.Throws<ToolFileException>(() => ToolFile.Read(_path + ".missing"));

    private IReadOnlyList<Tool> Read(string content)
    {
        File.WriteAllText(_path, content);
        return ToolFile.Read(_path);
    }
}
