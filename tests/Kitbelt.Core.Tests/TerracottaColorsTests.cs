using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class TerracottaColorsTests
{
    [Fact]
    public void Terracotta_can_be_read()
    {
        var colors = TerracottaColors.All.ToDictionary(color => color.Brush);

        Assert.Equal(TerracottaColors.All.Count, colors.Count);

        foreach (var text in new[] { "TextFillColorPrimaryBrush", "TextFillColorSecondaryBrush" })
        {
            foreach (var place in new[]
            {
                "WindowBackgroundBrush", "CardBackgroundFillColorDefaultBrush", "ControlFillColorDefaultBrush",
            })
            {
                Assert.True(Contrast(colors[text].Dark, colors[place].Dark) >= 4.5, $"{text} on {place}, dark");
                Assert.True(Contrast(colors[text].Light, colors[place].Light) >= 4.5, $"{text} on {place}, light");
            }
        }

        static double Contrast(string text, string place) =>
            Rgb.Contrast(Rgb.FromHex(text)!.Value, Rgb.FromHex(place)!.Value);
    }

    [Fact]
    public void Paints_every_name_of_a_brush_once()
    {
        var brushes = TerracottaColors.All
            .Concat(AccentShades.From(new Rgb(255, 255, 255)).Brushes)
            .SelectMany(color => BrushNames.Of(color.Brush))
            .ToArray();

        Assert.Equal(brushes.Length, brushes.Distinct().Count());
        Assert.Contains("ButtonBackground", BrushNames.Of("ControlFillColorDefaultBrush"));
        Assert.Contains("ToggleSwitchFillOn", BrushNames.Of("AccentFillColorDefaultBrush"));
        Assert.Equal(["WindowBackgroundBrush"], BrushNames.Of("WindowBackgroundBrush"));
    }
}
