using Kitbelt.Core;

namespace Kitbelt.Tools.Inspect;

/// <summary>How far it is from a part to the next edge on one side.</summary>
/// <param name="To">Whose edge it is.</param>
/// <param name="IsAround">Whether the part lies in it, so the gap is its padding.</param>
/// <param name="Line">Where the gap is on the screen.</param>
internal sealed record PartGap(string Side, int Pixels, ScreenPart To, bool IsAround, ScreenArea Line);

internal static class PartGaps
{
    /// <summary>One for each side that has something, in the order left, right, above, below.</summary>
    public static IReadOnlyList<PartGap> Around(ScreenPart part, IReadOnlyList<ScreenPart> parts)
    {
        PartGap?[] nearest = [null, null, null, null];
        var area = part.Area;

        foreach (var other in parts)
        {
            var to = other.Area;

            if (area.Contains(to))
            {
                continue;
            }

            if (to.Contains(area))
            {
                // An edge in the same place says nothing. It is mostly a box that only holds the part.
                Use(0, "Left", area.Left - to.Left, isAround: true);
                Use(1, "Right", to.Right - area.Right, isAround: true);
                Use(2, "Above", area.Top - to.Top, isAround: true);
                Use(3, "Below", to.Bottom - area.Bottom, isAround: true);
                continue;
            }

            if (Shared(area.Top, area.Bottom, to.Top, to.Bottom) > 0)
            {
                Use(0, "Left", area.Left - to.Right, isAround: false);
                Use(1, "Right", to.Left - area.Right, isAround: false);
            }

            if (Shared(area.Left, area.Right, to.Left, to.Right) > 0)
            {
                Use(2, "Above", area.Top - to.Bottom, isAround: false);
                Use(3, "Below", to.Top - area.Bottom, isAround: false);
            }

            void Use(int side, string name, int pixels, bool isAround)
            {
                if (pixels < (isAround ? 1 : 0) || (nearest[side] is { } best && best.Pixels <= pixels))
                {
                    return;
                }

                nearest[side] = new(name, pixels, other, isAround, LineTo(side, area, to, pixels, isAround));
            }
        }

        return [.. nearest.OfType<PartGap>()];
    }

    private static ScreenArea LineTo(int side, ScreenArea area, ScreenArea to, int pixels, bool isAround)
    {
        var middleX = isAround ? area.Left + (area.Width / 2) : Middle(area.Left, area.Right, to.Left, to.Right);
        var middleY = isAround ? area.Top + (area.Height / 2) : Middle(area.Top, area.Bottom, to.Top, to.Bottom);

        return side switch
        {
            0 => new(area.Left - pixels, middleY, pixels, 1),
            1 => new(area.Right, middleY, pixels, 1),
            2 => new(middleX, area.Top - pixels, 1, pixels),
            _ => new(middleX, area.Bottom, 1, pixels),
        };
    }

    private static int Shared(int start, int end, int otherStart, int otherEnd) =>
        Math.Min(end, otherEnd) - Math.Max(start, otherStart);

    /// <summary>In the middle of what both have, so the line touches both.</summary>
    private static int Middle(int start, int end, int otherStart, int otherEnd) =>
        (Math.Max(start, otherStart) + Math.Min(end, otherEnd)) / 2;
}
