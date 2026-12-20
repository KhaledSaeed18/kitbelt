using Kitbelt.Core;
using Kitbelt.Tools.ColorPicker;

namespace Kitbelt.Tools.Tests;

public class ColorPickerToolTests
{
    [Theory]
    [InlineData("HEX", "#030700")]
    [InlineData("RGB", "rgb(3, 7, 0)")]
    [InlineData("HSL", "hsl(94, 100%, 1%)")]
    public void Copies_the_pixel_in_the_chosen_format(string format, string expected)
    {
        var result = Read(format);

        Assert.Equal(expected, result.Text);
        Assert.Equal(new Rgb(3, 7, 0), result.Color);
    }

    [Fact]
    public void Lists_every_format_it_can_copy() =>
        Assert.Equal(ColorPickerTool.Tool.Options[0].Choices, Read("HEX").Values.Select(value => value.Name));

    [Fact]
    public void Starts_with_hex() =>
        Assert.Equal("HEX", new ToolOptions().Of(ColorPickerTool.Tool)["format"]);

    private static ScreenResult Read(string format) =>
        ColorPickerTool.Tool.Read(
            new ScreenSpot(new Picture(), 3, 7), new Dictionary<string, string> { ["format"] = format });

    /// <summary>Every pixel has its own place as its color.</summary>
    private sealed class Picture : IScreenPicture
    {
        public Rgb this[int x, int y] => new((byte)x, (byte)y, 0);
    }
}
