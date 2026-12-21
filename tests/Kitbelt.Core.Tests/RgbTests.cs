using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class RgbTests
{
    private static readonly Rgb White = new(255, 255, 255);
    private static readonly Rgb Black = new(0, 0, 0);

    [Theory]
    [InlineData("#d9634a", 0xD9, 0x63, 0x4A)]
    [InlineData("D9634A", 0xD9, 0x63, 0x4A)]
    [InlineData(" #fa0 ", 0xFF, 0xAA, 0x00)]
    public void Reads_a_color(string text, byte red, byte green, byte blue) =>
        Assert.Equal(new Rgb(red, green, blue), Rgb.FromHex(text));

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#d963")]
    [InlineData("#d9634aff")]
    [InlineData("#gggggg")]
    [InlineData("+12345")]
    [InlineData(" 1 2 3")]
    [InlineData("terracotta")]
    public void Knows_what_is_no_color(string text) => Assert.Null(Rgb.FromHex(text));

    [Fact]
    public void Measures_contrast_as_the_web_does()
    {
        Assert.Equal(21, Rgb.Contrast(White, Black), 2);
        Assert.Equal(1, Rgb.Contrast(White, White), 2);
        Assert.Equal(4.54, Rgb.Contrast(new(0x76, 0x76, 0x76), White), 2);
    }
}
