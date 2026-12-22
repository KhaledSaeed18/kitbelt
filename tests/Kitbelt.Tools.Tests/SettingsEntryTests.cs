using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

public class SettingsEntryTests
{
    private static readonly ToolSearch Search = new([.. ToolList.All, SettingsEntry.Tool]);

    [Theory]
    [InlineData("settings")]
    [InlineData("set")]
    [InlineData("setings")]
    [InlineData("preferences")]
    [InlineData("options")]
    [InlineData("dark")]
    [InlineData("theme")]
    [InlineData("hotkey")]
    [InlineData("script")]
    [InlineData("my scripts")]
    [InlineData("new tool")]
    [InlineData("add tool")]
    [InlineData("custom tool")]
    [InlineData("own tools")]
    public void Search_finds_the_settings_first(string typed) =>
        Assert.Same(SettingsEntry.Tool, Search.Find(typed)[0]);

    [Fact]
    public void Every_tool_still_comes_first_for_its_own_words()
    {
        foreach (var tool in ToolList.All)
        {
            Assert.All([tool.Name, .. tool.OtherWords], word => Assert.Same(tool, Search.Find(word)[0]));
        }
    }
}
