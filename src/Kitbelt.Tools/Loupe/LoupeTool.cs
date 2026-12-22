using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Loupe;

/// <summary>Shows what is at the pointer larger, while everything goes on as usual.</summary>
public static class LoupeTool
{
    private const string Zoom = "zoom";

    public static BackgroundTool Tool { get; } = new()
    {
        Id = "loupe",
        Name = "Loupe",
        Description = "A magnified view under the pointer",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uE8A3",
        OtherWords = ["magnifier", "zoom", "enlarge", "magnify", "magnifying glass"],
        Options = [new(Zoom, "Larger by", "4 times", "2 times", "8 times", "16 times")],
        On = "The loupe follows the pointer",
        Off = "The loupe is off",
        Hint = "You can go on clicking and typing as usual. Open Loupe again from another app to turn it off.",
        Ends = [new("Turn on")],
        StartsWhenOpened = true,
        Start = options => new LoupeWindow(int.Parse(options[Zoom].Split(' ')[0], CultureInfo.InvariantCulture)),
    };
}
