using Kitbelt.Core;

namespace Kitbelt.Tools.ColorPicker;

/// <summary>Copies the color of any pixel on the screen.</summary>
public static class ColorPickerTool
{
    private const string Format = "format";

    private static readonly (string Name, Func<Rgb, string> Write)[] Formats =
    [
        ("HEX", ColorText.Hex),
        ("RGB", ColorText.RedGreenBlue),
        ("HSL", ColorText.Hsl),
        ("OKLCH", ColorText.Oklch),
    ];

    public static ScreenTool Tool { get; } = new()
    {
        Id = "color-picker",
        Name = "Color picker",
        Description = "Copy the color of any pixel",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uEF3C",
        OtherWords =
        [
            "eyedropper", "pick color", "pixel color", "sample color", "hex", "hex code", "pipette", "rgb",
        ],
        Options = [new(Format, "Copy as", [.. Formats.Select(format => format.Name)])],
        Start = "Pick a color",
        Hint = "Point at any pixel on the screen and click to copy its color.",
        Read = Read,
    };

    private static ScreenResult Read(ScreenSpot spot, IReadOnlyDictionary<string, string> options)
    {
        var color = spot.Picture[spot.X, spot.Y];
        ScreenValue[] values = [.. Formats.Select(format => new ScreenValue(format.Name, format.Write(color)))];

        return new ScreenResult(values.First(value => value.Name == options[Format]).Text)
        {
            Color = color,
            Values = values,
        };
    }
}
