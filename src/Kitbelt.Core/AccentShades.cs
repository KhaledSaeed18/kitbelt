namespace Kitbelt.Core;

/// <summary>
/// An accent color, and the lighter and darker ones that Windows makes of it. Controls use the light ones
/// on dark and the dark ones on light, so each is moved until it can be read there.
/// </summary>
public sealed record AccentShades(Rgb Base, Rgb Light1, Rgb Light2, Rgb Light3, Rgb Dark1, Rgb Dark2, Rgb Dark3)
{
    private const double Readable = 4.5;

    private static readonly Rgb White = new(255, 255, 255);
    private static readonly Rgb Black = new(0, 0, 0);

    // The lightest place for text on dark, and the darkest one on light.
    private static readonly Rgb OnDark = new(0x33, 0x33, 0x33);
    private static readonly Rgb OnLight = new(0xE3, 0xDD, 0xD3);

    public static AccentShades From(Rgb color)
    {
        // Buttons: black text on light2, and white text on dark1.
        var light2 = Until(color, White, Black);
        var dark1 = Until(color, Black, White);
        var dark2 = Until(dark1, Black, OnLight);

        return new(
            Base: dark1,
            Light1: color.Mix(White, 0.15),
            Light2: light2,
            Light3: Until(light2, White, OnDark),
            Dark1: dark1,
            Dark2: dark2,
            Dark3: dark2.Mix(Black, 0.2));
    }

    /// <summary>The brushes of WinUI that Windows would fill with its own accent color.</summary>
    public IReadOnlyList<BrushColor> Brushes =>
    [
        new("AccentFillColorDefaultBrush", Hex(Light2), Hex(Dark1)),
        new("AccentFillColorSecondaryBrush", Hex(Light2, "e6"), Hex(Dark1, "e6")),
        new("AccentFillColorTertiaryBrush", Hex(Light2, "cc"), Hex(Dark1, "cc")),
        new("AccentFillColorSelectedTextBackgroundBrush", Hex(Base), Hex(Base)),
        new("AccentTextFillColorPrimaryBrush", Hex(Light3), Hex(Dark2)),
        new("AccentTextFillColorSecondaryBrush", Hex(Light3), Hex(Dark3)),
        new("AccentTextFillColorTertiaryBrush", Hex(Light2), Hex(Dark2)),
        new("AccentAAFillColorDefaultBrush", Hex(Light2), Hex(Dark1)),
        new("AccentAAFillColorSecondaryBrush", Hex(Light3), Hex(Dark2)),
        new("AccentAAFillColorTertiaryBrush", Hex(Light1), Hex(Base)),
        new("SystemFillColorAttentionBrush", Hex(Light2), Hex(Dark1)),
    ];

    private static string Hex(Rgb color, string alpha = "") =>
        $"#{alpha}{color.Red:x2}{color.Green:x2}{color.Blue:x2}";

    /// <summary>As close to the color as possible, but readable on the other one.</summary>
    private static Rgb Until(Rgb color, Rgb towards, Rgb on)
    {
        var shade = color;

        for (var percent = 1; Rgb.Contrast(shade, on) < Readable && percent <= 100; percent++)
        {
            shade = color.Mix(towards, percent / 100.0);
        }

        return shade;
    }
}
