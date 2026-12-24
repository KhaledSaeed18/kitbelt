namespace Kitbelt.Tools.Rulers;

/// <param name="At">The pixel of the screen it is for.</param>
/// <param name="Part">How much of the thickness of the ruler it takes, from 0 to 1.</param>
internal readonly record struct Tick(int At, double Part, bool HasNumber);

/// <summary>The number of a guide on a ruler. It lies next to its pixel.</summary>
internal readonly record struct Flag(int At, int Start, int End);

/// <summary>Where things are along a ruler. All sizes are pixels of the screen.</summary>
/// <param name="scale">The display scaling, 1 for 100%.</param>
internal sealed class RulerLayout(double scale)
{
    public int Thickness { get; } = (int)Math.Round(20 * scale);

    /// <summary>Marks at round numbers. With more scaling they are further apart, so they stay readable.</summary>
    public IEnumerable<Tick> Ticks(int from, int to)
    {
        var step = scale < 1.75 ? 10 : 20;

        for (var at = (from + step - 1) / step * step; at < to; at += step)
        {
            yield return at % (step * 10) == 0 ? new(at, 1, true)
                : at % (step * 5) == 0 ? new(at, 0.5, false)
                : new(at, 0.25, false);
        }
    }

    /// <summary>Lies after its pixel, or before it at the end of the ruler.</summary>
    public static Flag FlagFor(int at, int width, int end) =>
        at + width <= end ? new(at, at, at + width) : new(at, at + 1 - width, at + 1);

    /// <summary>
    /// The guide that is meant by a click, or -1. What is close to its pixel counts first, because a number
    /// can lie over another guide. Of several numbers it is the one on top, the last.
    /// </summary>
    public int Find(IReadOnlyList<Flag> flags, int at)
    {
        var reach = (int)Math.Round(3 * scale);
        var closest = -1;

        for (var index = 0; index < flags.Count; index++)
        {
            var distance = Math.Abs(flags[index].At - at);

            if (distance <= reach && (closest < 0 || distance < Math.Abs(flags[closest].At - at)))
            {
                closest = index;
            }
        }

        for (var index = flags.Count - 1; closest < 0 && index >= 0; index--)
        {
            closest = flags[index].Start <= at && at < flags[index].End ? index : -1;
        }

        return closest;
    }

    /// <summary>A hand always moves a little while it clicks.</summary>
    public bool IsDragged(int from, int to) => Math.Abs(to - from) >= 3 * scale;
}
