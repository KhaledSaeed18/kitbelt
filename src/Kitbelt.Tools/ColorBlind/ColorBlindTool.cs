using Kitbelt.Core;

namespace Kitbelt.Tools.ColorBlind;

/// <summary>Shows the screen as someone color-blind sees it.</summary>
public static class ColorBlindTool
{
    public static ScreenTool Tool { get; } = new()
    {
        Id = "color-blind",
        Name = "Color-blind preview",
        Description = "See a screen as someone color-blind does",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uE890",
        OtherWords =
        [
            "color blindness", "colorblind", "deuteranopia", "protanopia", "tritanopia", "achromatopsia",
            "vision deficiency", "red green", "grayscale", "daltonism", "monochrome",
        ],
        Start = "Show the screen",
        Hint = "The screen stands still and shows how someone green-blind sees it. Click for the next kind, or press 1 to 5. Esc closes it.",
        Aim = ScreenAim.View,
        Read = (_, _) => new(""),
        Views =
        [
            new("Green-blind (deuteranopia)", pixels => ColorVision.Simulate(pixels, ColorVision.NoGreen)),
            new("Red-blind (protanopia)", pixels => ColorVision.Simulate(pixels, ColorVision.NoRed)),
            new("Blue-blind (tritanopia)", pixels => ColorVision.Simulate(pixels, ColorVision.NoBlue)),
            new("No color (achromatopsia)", pixels => ColorVision.Simulate(pixels, ColorVision.NoColor)),
            new("Usual colors", null),
        ],
    };
}
