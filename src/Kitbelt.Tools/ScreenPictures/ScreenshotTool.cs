using Kitbelt.Core;

namespace Kitbelt.Tools.ScreenPictures;

/// <summary>Takes a picture of a window or of any part of the screen.</summary>
public static class ScreenshotTool
{
    public static ScreenTool Tool { get; } = new()
    {
        Id = "screenshot",
        Name = "Screenshot",
        Description = "Capture the screen, add arrows, hide parts",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uE722",
        OtherWords = ["screen capture", "snip", "annotate", "blur", "print screen", "take screenshot", "screen grab", "crop", "redact"],
        Start = "Take a screenshot",
        Hint = "Click a window, or drag over a part of the screen. The picture is copied, and you can draw on it here.",
        Aim = ScreenAim.AreaOrWindow,
        ClickNote = "Click a window or drag",
        TakesPicture = true,
        Read = (spot, _) => new((spot.Area ?? spot.Window) is { } area ? $"{area.Width} × {area.Height}" : ""),
    };
}
