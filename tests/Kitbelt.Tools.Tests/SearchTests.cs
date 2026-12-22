using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

/// <summary>What people type to find a tool, when it is neither its name nor one of its other words.</summary>
public class SearchTests
{
    private static readonly ToolSearch Search = new(ToolList.All);

    [Theory]
    [InlineData("hex", "color-picker")]
    [InlineData("git", "projects")]
    [InlineData("jsn", "json")]
    [InlineData("tme", "dates")]
    [InlineData("hsh", "hashes")]
    [InlineData("jtw", "jwt")]
    public void Puts_the_tool_first(string typed, string id) => Assert.Equal(id, Search.Find(typed)[0].Id);
}
