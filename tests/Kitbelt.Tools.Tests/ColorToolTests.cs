using Kitbelt.Tools.Colors;

namespace Kitbelt.Tools.Tests;

public class ColorToolTests
{
    [Fact]
    public void Shows_a_color_in_every_form() => Assert.Equal(
        """
        HEX    #008080
        RGB    rgb(0, 128, 128)
        HSL    hsl(180, 100%, 25%)
        OKLCH  oklch(54.31% 0.09271 194.77)
        Name   teal
        """.ReplaceLineEndings("\n"),
        ColorTool.Tool.With("teal").Text);

    [Theory]
    [InlineData("#0A7D5A", "#0a7d5a")]
    [InlineData("0a7d5a", "#0a7d5a")]
    [InlineData("#abc", "#aabbcc")]
    [InlineData("#abc8", "#aabbcc88")]
    [InlineData("#0a7d5aff", "#0a7d5a")]
    [InlineData("  color: rgb(10 125 90);", "#0a7d5a")]
    [InlineData("rgba(10, 125, 90, 0.5)", "#0a7d5a80")]
    [InlineData("rgb(10 125 90 / 50%)", "#0a7d5a80")]
    [InlineData("rgba(10, 125, 90)", "#0a7d5a")]
    [InlineData("hsl(180, 100%, 25%)", "#008080")]
    [InlineData("oklch(54.31% 0.09268 194.77 / .5)", "#00808080")]
    [InlineData("\"DarkSlateGrey\"", "#2f4f4f")]
    [InlineData("rebeccapurple", "#663399")]
    public void Reads_what_css_writes(string typed, string hex) => Assert.Equal(hex, ColorTool.Tool.With(typed, ("form", "HEX")).Text);

    [Theory]
    [InlineData("RGB", "rgba(10, 125, 90, 0.5)")]
    [InlineData("HSL", "hsla(162, 85%, 26%, 0.5)")]
    [InlineData("OKLCH", "oklch(52.06% 0.10814 164.85 / 0.5)")]
    public void Keeps_what_shines_through(string form, string css) =>
        Assert.Equal(css[..8], ColorTool.Tool.With("#0a7d5a80", ("form", form)).Text[..8]);

    [Fact]
    public void Gives_the_same_color_back()
    {
        foreach (var form in (string[])["RGB", "OKLCH"])
        {
            for (var alpha = 0; alpha < 256; alpha++)
            {
                var hex = $"#0a7d5a{alpha:x2}";
                Assert.Equal(alpha == 255 ? hex[..7] : hex, ColorTool.Tool.With(ColorTool.Tool.With(hex, ("form", form)).Text, ("form", "HEX")).Text);
            }
        }
    }

    [Fact]
    public void Takes_a_list() => Assert.Equal("#ff0000\n#0000ff", ColorTool.Tool.With("red\n\nblue\n", ("form", "HEX")).Text);

    [Theory]
    [InlineData("red\n reddish", 5)]
    [InlineData("rgb(300, 0, 0)", 0)]
    [InlineData("#12345", 0)]
    [InlineData("#fff #000", 0)]
    [InlineData("buttonface", 0)]
    public void Says_what_is_no_color(string typed, int position) => Assert.Equal(position, ColorTool.Tool.With(typed).Problem?.Position);
}
