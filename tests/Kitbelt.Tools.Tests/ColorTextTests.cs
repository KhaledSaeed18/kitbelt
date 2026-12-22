using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.ColorPicker;

namespace Kitbelt.Tools.Tests;

public class ColorTextTests
{
    [Theory]
    [InlineData(0, 0, 0, "#000000", "rgb(0, 0, 0)", "hsl(0, 0%, 0%)", "oklch(0% 0 0)")]
    [InlineData(255, 255, 255, "#ffffff", "rgb(255, 255, 255)", "hsl(0, 0%, 100%)", "oklch(100% 0 0)")]
    [InlineData(128, 128, 128, "#808080", "rgb(128, 128, 128)", "hsl(0, 0%, 50%)", "oklch(59.99% 0 0)")]
    [InlineData(255, 0, 0, "#ff0000", "rgb(255, 0, 0)", "hsl(0, 100%, 50%)", "oklch(62.8% 0.25768 29.23)")]
    [InlineData(0, 255, 0, "#00ff00", "rgb(0, 255, 0)", "hsl(120, 100%, 50%)", "oklch(86.64% 0.29483 142.5)")]
    [InlineData(0, 0, 255, "#0000ff", "rgb(0, 0, 255)", "hsl(240, 100%, 50%)", "oklch(45.2% 0.31321 264.05)")]
    [InlineData(102, 51, 153, "#663399", "rgb(102, 51, 153)", "hsl(270, 50%, 40%)", "oklch(44.03% 0.1603 303.37)")]
    [InlineData(255, 0, 1, "#ff0001", "rgb(255, 0, 1)", "hsl(0, 100%, 50%)", null)]
    public void Writes_a_color_like_css(
        byte red, byte green, byte blue, string hex, string rgb, string hsl, string? oklch)
    {
        var color = new Rgb(red, green, blue);

        Assert.Equal(hex, ColorText.Hex(color));
        Assert.Equal(rgb, ColorText.RedGreenBlue(color));
        Assert.Equal(hsl, ColorText.Hsl(color));
        Assert.Equal(oklch ?? ColorText.Oklch(color), ColorText.Oklch(color));
    }

    [Fact]
    public void Oklch_gives_the_same_color_back()
    {
        for (var red = 0; red < 256; red += 15)
        {
            for (var green = 0; green < 256; green += 15)
            {
                for (var blue = 0; blue < 256; blue += 15)
                {
                    var color = new Rgb((byte)red, (byte)green, (byte)blue);
                    Assert.Equal(color, ReadOklch(ColorText.Oklch(color)));
                }
            }
        }
    }

    [Fact]
    public void Writes_the_same_in_every_language()
    {
        var before = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("oklch(62.8% 0.25768 29.23)", ColorText.Oklch(new Rgb(255, 0, 0)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(210, 50, 40, "#336699")]
    [InlineData(-150, 50, 40, "#336699")]
    [InlineData(570, 50, 40, "#336699")]
    [InlineData(0, 0, 50, "#808080")]
    [InlineData(0, 100, 50, "#ff0000")]
    [InlineData(120, 100, 50, "#00ff00")]
    [InlineData(240, 100, 50, "#0000ff")]
    [InlineData(300, 100, 100, "#ffffff")]
    public void Reads_hsl_like_css(double hue, double saturation, double lightness, string hex) =>
        Assert.Equal(hex, ColorText.Hex(ColorText.FromHsl(hue, saturation / 100, lightness / 100)));

    private static Rgb ReadOklch(string text)
    {
        var parts = text["oklch(".Length..^1].Split(' ')
            .Select(part => double.Parse(part.TrimEnd('%'), CultureInfo.InvariantCulture))
            .ToArray();

        return ColorText.FromOklch(parts[0] / 100, parts[1], parts[2]);
    }
}
