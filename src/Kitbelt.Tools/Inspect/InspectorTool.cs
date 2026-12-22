using Kitbelt.Core;
using Kitbelt.Tools.Measure;

namespace Kitbelt.Tools.Inspect;

/// <summary>Says what a part of any app is, how large it is, and how far it is to what is around it.</summary>
public static class InspectorTool
{
    private const int LongestName = 200;

    public static ScreenTool Tool { get; } = new()
    {
        Id = "inspector",
        Name = "Inspector",
        Description = "Size, spacing and role of anything on screen",
        Group = ToolGroups.Screen,
        Section = "Measure and inspect",
        Icon = "\uE773",
        OtherWords = ["inspect element", "spacing", "padding", "margin", "dev tools", "accessibility", "ui automation", "control"],
        Options = [ScreenUnit.Option],
        Start = "Inspect",
        Hint = "Point at a button, a text or anything else in an app, and click. The size is copied.",
        Aim = ScreenAim.Part,
        Read = Read,
    };

    private static ScreenResult Read(ScreenSpot spot, IReadOnlyDictionary<string, string> options)
    {
        var scale = ScreenUnit.Of(spot, options);

        if (spot.Parts is not { } parts || Smallest(parts.Where(part => part.Area.Contains(spot.X, spot.Y))) is not { } part)
        {
            return OnlyWindow(spot, scale);
        }

        var gaps = PartGaps.Around(part, parts);
        var name = Shorten(part.Name);
        var size = SizeOf(part.Area, scale);
        List<ScreenValue> values = [new("Size", size), new("Role", part.Role) { IsToCopy = false }];

        if (name.Length > 0)
        {
            values.Add(new("Name", name));
        }

        if (part.Id.Length > 0)
        {
            values.Add(new("Id", part.Id));
        }

        values.AddRange(gaps.Select(gap =>
            new ScreenValue(gap.Side, $"{ScreenUnit.Write(gap.Pixels / scale)} {Describe(gap)}") { IsToCopy = false }));

        return new(size)
        {
            Remark = name.Length > 0 ? $"{part.Role} {name}" : part.Role,
            Values = values,
            Marked = part.Area,
            Gaps = [.. gaps.Where(gap => gap.Pixels > 0).Select(gap => new ScreenGap(gap.Line, ScreenUnit.Write(gap.Pixels / scale)))],
        };
    }

    /// <summary>An app that hangs says nothing, but Windows knows how large its window is.</summary>
    private static ScreenResult OnlyWindow(ScreenSpot spot, double scale)
    {
        if (spot.Window is not { } window)
        {
            return new("") { Problem = "Nothing is described here" };
        }

        var size = SizeOf(window, scale);

        return new(size)
        {
            Remark = spot.Parts is null ? "window, still reading" : "only the window",
            Values = [new("Size", size), new("Role", "window") { IsToCopy = false }],
            Marked = window,
        };
    }

    private static string SizeOf(ScreenArea area, double scale) =>
        $"{ScreenUnit.Write(area.Width / scale)} × {ScreenUnit.Write(area.Height / scale)}";

    private static string Describe(PartGap gap)
    {
        var name = Shorten(gap.To.Name);
        return $"to {(gap.IsAround ? "the edge of " : "")}{gap.To.Role}{(name.Length > 0 ? $" {name}" : "")}";
    }

    /// <summary>Of two that are just as large, the inner one comes later.</summary>
    private static ScreenPart? Smallest(IEnumerable<ScreenPart> parts) =>
        parts.Reverse().MinBy(part => (long)part.Area.Width * part.Area.Height);

    /// <summary>A name can be a whole page of text.</summary>
    private static string Shorten(string name)
    {
        var line = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= LongestName ? line : $"{line[..LongestName]}…";
    }
}
