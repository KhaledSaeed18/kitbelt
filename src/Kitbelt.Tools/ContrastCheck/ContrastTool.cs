using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.ColorPicker;

namespace Kitbelt.Tools.ContrastCheck;

/// <summary>Says whether a text can be read on its background, as the guidelines for the web (WCAG 2.2) count it.</summary>
public static class ContrastTool
{
    // https://www.w3.org/TR/WCAG22/#contrast-minimum, #contrast-enhanced and #non-text-contrast
    private const double LargeOrIcon = 3;
    private const double Normal = 4.5;
    private const double Strict = 7;

    public static ScreenTool Tool { get; } = new()
    {
        Id = "contrast",
        Name = "Contrast check",
        Description = "See if text is readable on its background",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uE7A1",
        OtherWords = ["wcag", "readable", "contrast ratio", "a11y", "color contrast", "legibility"],
        Start = "Check colors on the screen",
        Hint = "Click a pixel of the text, then one of its background. The contrast is copied.",
        Aim = ScreenAim.TwoPixels,
        ClickNote = "Click the background",
        Read = Read,
        Typing = new("Or type two colors, such as #777 on white", "It takes two solid colors, in HEX, as rgb(), hsl() or oklch(), or black and white.", ReadTyped),
    };

    private static ScreenResult Read(ScreenSpot spot, IReadOnlyDictionary<string, string> options)
    {
        var color = spot.Picture[spot.X, spot.Y];
        return spot.First is { } text ? Check(spot.Picture[text.X, text.Y], color) : new("Click the text") { Color = color };
    }

    private static ScreenResult? ReadTyped(string typed) =>
        TypedColors.Read(typed) is [var text, var background] ? Check(text, background) : null;

    private static ScreenResult Check(Rgb text, Rgb background)
    {
        var contrast = Rgb.Contrast(text, background);
        List<ScreenValue> values =
        [
            new("Contrast", Ratio(contrast)),
            Said("Normal text", contrast >= Strict ? "Passes AA and AAA" : contrast >= Normal ? "Passes AA" : "Too weak, AA needs 4.5:1"),
            Said("Large text", contrast >= Normal ? "Passes AA and AAA" : contrast >= LargeOrIcon ? "Passes AA" : "Too weak, AA needs 3:1"),
            Said("Icons", contrast >= LargeOrIcon ? "Passes AA" : "Too weak, AA needs 3:1"),
            new("Text", ColorText.Hex(text)),
            new("Background", ColorText.Hex(background)),
        ];

        if (contrast < Normal)
        {
            values.Add(new("Better text", ColorText.Hex(Better(text, background))));
        }

        return new(Ratio(contrast))
        {
            Remark = contrast >= Normal ? "readable" : contrast >= LargeOrIcon ? "only for large text" : "too weak",
            Color = background,
            TextColor = text,
            Values = values,
        };
    }

    private static ScreenValue Said(string name, string text) => new(name, text) { IsToCopy = false };

    /// <summary>Not rounded, because 4.499 isn't enough and must not look like it.</summary>
    private static string Ratio(double contrast) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Floor((contrast * 100) + 1e-9) / 100:0.##}:1");

    /// <summary>The closest color for normal text, lighter or darker. Black or white can be read on any background.</summary>
    private static Rgb Better(Rgb text, Rgb background)
    {
        const int steps = 200;

        for (var step = 1; step < steps; step++)
        {
            foreach (var end in (Rgb[])[new(0, 0, 0), new(255, 255, 255)])
            {
                var better = text.Mix(end, step / (double)steps);

                if (Rgb.Contrast(better, background) >= Normal)
                {
                    return better;
                }
            }
        }

        return Rgb.Contrast(new(0, 0, 0), background) >= Normal ? new(0, 0, 0) : new(255, 255, 255);
    }
}
