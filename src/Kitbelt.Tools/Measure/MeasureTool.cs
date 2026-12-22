using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Measure;

/// <summary>Says how large something on the screen is, or how far apart.</summary>
public static class MeasureTool
{
    private const string Unit = "unit";
    private const string Unscaled = "Pixels at 100% scaling, as in CSS";

    public static ScreenTool Tool { get; } = new()
    {
        Id = "measure",
        Name = "Measure",
        Description = "Drag to measure any distance",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uED5E",
        OtherWords = ["pixels", "distance", "screen ruler", "width and height", "size on screen"],
        Options = [new(Unit, "Count in", ["Pixels of the screen", Unscaled])],
        Start = "Measure",
        Hint = "Drag from one corner to the other, or click both. The size is copied.",
        Aim = ScreenAim.Area,
        Read = Read,
    };

    private static ScreenResult Read(ScreenSpot spot, IReadOnlyDictionary<string, string> options)
    {
        if (spot.Area is not { } area)
        {
            return new("Drag, or click both corners");
        }

        var scale = options[Unit] == Unscaled ? spot.Scale : 1;
        double width = area.Width / scale, height = area.Height / scale;
        var size = $"{Number(width)} × {Number(height)}";

        return new(size)
        {
            Values =
            [
                new("Size", size),
                new("Width", Number(width)),
                new("Height", Number(height)),
                new("Diagonal", Number(Math.Sqrt((width * width) + (height * height)))),
            ],
        };
    }

    private static string Number(double pixels) => Math.Round(pixels, 2).ToString(CultureInfo.InvariantCulture);
}
