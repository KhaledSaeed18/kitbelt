using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Design;

/// <summary>Lays a design over the running app, to see where the two differ.</summary>
public static class DesignTool
{
    private const string Opacity = "opacity";
    private const string Size = "size";

    // The first one is the default.
    private static readonly (string Name, double? Factor)[] Sizes =
    [
        ("Its own pixels", 1),
        ("Half, for a design saved at 2x", 1 / 2.0),
        ("A third, for a design saved at 3x", 1 / 3.0),
        ("Larger by the display scaling, as in CSS", null),
    ];

    public static BackgroundPicture Design { get; } =
        new("Design", "Open an image of the design, paste one, or drop one here.");

    public static BackgroundText Place { get; } =
        new("Place", "x 100, y 80", typed => DesignPlace.Read(typed).ToString());

    public static BackgroundTool Tool { get; } = new()
    {
        Id = "design-overlay",
        Name = "Design overlay",
        Description = "Lay a design over the running app",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uE81E",
        OtherWords =
        [
            "figma", "mockup", "pixel perfect", "overlay image", "compare design", "transparent image",
            "image on top", "onion skin", "opacity",
        ],
        Options =
        [
            new(Opacity, "Opacity", "50%", "25%", "75%", "100%"),
            new(Size, "Size", [.. Sizes.Select(size => size.Name)]),
        ],
        On = "The design is on the screen",
        Off = "The design is off",
        Hint = "Drag the handle at its upper left corner to move the design. Click the handle to hide it, and again "
            + "to show it. Clicks on the design go to the app below. Open this tool again from another app to turn it off.",
        Ends = [new("Turn on")],
        StartsWhenOpened = true,
        Text = Place,
        Picture = Design,
        Start = options => new DesignOverlay(
            Design, Place,
            int.Parse(options[Opacity].TrimEnd('%'), CultureInfo.InvariantCulture) / 100.0,
            Sizes.First(size => size.Name == options[Size]).Factor),
    };
}
