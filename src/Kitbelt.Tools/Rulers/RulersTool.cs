using Kitbelt.Core;

namespace Kitbelt.Tools.Rulers;

/// <summary>Rulers at the edges of every screen, and lines that stay on top of all apps.</summary>
public static class RulersTool
{
    private const string Show = "show";
    private const string OnlyGuides = "Only the guides";

    public static BackgroundText Guides { get; } =
        new("Guides", "x 320, y 96", typed => Guide.Write(Guide.Read(typed)));

    public static BackgroundTool Tool { get; } = new()
    {
        Id = "rulers",
        Name = "Rulers and guides",
        Description = "Rulers, and guides that stay on screen",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uF0E2",
        OtherWords =
        [
            "guides", "guide lines", "alignment", "align", "grid", "lines on screen", "pixel ruler",
            "crosshair", "vertical line", "horizontal line",
        ],
        Options = [new(Show, "Show", "Rulers and guides", OnlyGuides)],
        On = "The rulers and guides are on",
        Off = "The rulers and guides are off",
        Hint = "Click a ruler to place a guide. Drag its number to move it, or click the number to remove it. "
            + "You can also type all of them above and press Enter, or empty the box to remove them all. "
            + "Open this tool again from another app to turn it off.",
        Ends = [new("Turn on")],
        StartsWhenOpened = true,
        Text = Guides,
        Start = options => new RulerOverlay(Guides, hasRulers: options[Show] != OnlyGuides),
    };
}
