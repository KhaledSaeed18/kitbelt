using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

/// <summary>What people type to find a tool when they don't know its name.</summary>
public class SearchTests
{
    private static readonly ToolSearch Search = new(ToolList.All);

    [Theory]
    [InlineData("hex", "color-picker")]
    [InlineData("git", "git-overview")]
    [InlineData("git repository", "projects")]
    [InlineData("commit", "git-overview")]
    [InlineData("did i push", "git-overview")]
    [InlineData("jsn", "json")]
    [InlineData("tme", "dates")]
    [InlineData("hsh", "hashes")]
    [InlineData("jtw", "jwt")]
    [InlineData("take screenshot", "screenshot")]
    [InlineData("screen grab", "screenshot")]
    [InlineData("crop", "screenshot")]
    [InlineData("redact", "screenshot")]
    [InlineData("read text from image", "screen-text")]
    [InlineData("text from picture", "screen-text")]
    [InlineData("margin", "inspector")]
    [InlineData("dev tools", "inspector")]
    [InlineData("magnifying glass", "loupe")]
    [InlineData("guide lines", "rulers")]
    [InlineData("ruler", "rulers")]
    [InlineData("figma", "design-overlay")]
    [InlineData("colorblind", "color-blind")]
    [InlineData("deuteranopia", "color-blind")]
    [InlineData("resize image", "image-convert")]
    [InlineData("webp", "image-convert")]
    [InlineData("favicon", "app-icons")]
    [InlineData("ico", "app-icons")]
    [InlineData("pixel perfect", "design-overlay")]
    [InlineData("shrink", "image-convert")]
    [InlineData("photo", "image-convert")]
    [InlineData("gif", "image-convert")]
    [InlineData("remove metadata", "image-convert")]
    [InlineData("logo", "app-icons")]
    [InlineData("png to ico", "app-icons")]
    [InlineData("ios icon", "app-icons")]
    [InlineData("manifest", "app-icons")]
    [InlineData("crosshair", "rulers")]
    [InlineData("vertical line", "rulers")]
    [InlineData("onion skin", "design-overlay")]
    [InlineData("daltonism", "color-blind")]
    [InlineData("rgb", "color-picker")]
    [InlineData("pipette", "color-picker")]
    [InlineData("scan text", "screen-text")]
    [InlineData("legibility", "contrast")]
    [InlineData("new prompt", "prompts")]
    [InlineData("snippets", "prompts")]
    public void Puts_the_tool_first(string typed, string id) => Assert.Equal(id, Search.Find(typed)[0].Id);
}
