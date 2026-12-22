using Kitbelt.Core;

namespace Kitbelt.Tools.Measure;

/// <summary>Says how large something on the screen is, or how far apart.</summary>
public static class MeasureTool
{
    public static ScreenTool Tool { get; } = new()
    {
        Id = "measure",
        Name = "Measure",
        Description = "Drag to measure any distance",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uED5E",
        OtherWords = ["pixels", "distance", "screen ruler", "width and height", "size on screen"],
        Options = [ScreenUnit.Option],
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

        var scale = ScreenUnit.Of(spot, options);
        double width = area.Width / scale, height = area.Height / scale;
        var size = $"{ScreenUnit.Write(width)} × {ScreenUnit.Write(height)}";

        return new(size)
        {
            Values =
            [
                new("Size", size),
                new("Width", ScreenUnit.Write(width)),
                new("Height", ScreenUnit.Write(height)),
                new("Diagonal", ScreenUnit.Write(Math.Sqrt((width * width) + (height * height)))),
            ],
        };
    }
}
