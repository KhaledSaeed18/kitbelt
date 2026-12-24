using Kitbelt.Tools.ColorBlind;

namespace Kitbelt.Tools.Tests;

public class ColorVisionTests
{
    private static readonly IReadOnlyList<float>[] All = [ColorVision.NoRed, ColorVision.NoGreen, ColorVision.NoBlue, ColorVision.NoColor];

    private static (int Red, int Green, int Blue) See(IReadOnlyList<float> change, byte red, byte green, byte blue)
    {
        var seen = ColorVision.Simulate([blue, green, red, 9], change);
        Assert.Equal(9, seen[3]);
        return (seen[2], seen[1], seen[0]);
    }

    /// <summary>Worked out by itself, straight from the formulas.</summary>
    [Fact]
    public void Calculates_with_light_and_not_with_color_values()
    {
        static double Light(int value) => value / 255.0 <= 0.04045 ? value / 255.0 / 12.92 : Math.Pow(((value / 255.0) + 0.055) / 1.055, 2.4);
        static double Value(double light) => 255 * (light <= 0.0031308 ? light * 12.92 : (1.055 * Math.Pow(light, 1 / 2.4)) - 0.055);

        foreach (var change in All)
        {
            for (var at = 0; at < 4096; at++)
            {
                var (red, green, blue) = ((at & 15) * 17, ((at >> 4) & 15) * 17, (at >> 8) * 17);
                var seen = See(change, (byte)red, (byte)green, (byte)blue);

                foreach (var (line, part) in (int[])[seen.Red, seen.Green, seen.Blue] is var parts ? parts.Index() : [])
                {
                    var light = (change[line * 3] * Light(red)) + (change[(line * 3) + 1] * Light(green)) + (change[(line * 3) + 2] * Light(blue));
                    Assert.InRange(part - Value(Math.Clamp(light, 0, 1)), -0.65, 0.65);
                }
            }
        }
    }

    [Fact]
    public void Gray_stays_gray()
    {
        foreach (var change in All)
        {
            for (var value = 0; value < 256; value++)
            {
                Assert.Equal((value, value, value), See(change, (byte)value, (byte)value, (byte)value));
            }
        }
    }

    [Fact]
    public void Red_and_green_get_closer_without_green_cones_but_not_without_blue_ones()
    {
        static double Apart(IReadOnlyList<float> change)
        {
            var (one, other) = (See(change, 200, 60, 60), See(change, 90, 130, 60));
            return Math.Abs(one.Red - other.Red) + Math.Abs(one.Green - other.Green) + Math.Abs(one.Blue - other.Blue);
        }

        Assert.True(Apart(ColorVision.NoGreen) < 60);
        Assert.True(Apart(ColorVision.NoBlue) > 120);
    }

    [Fact]
    public void Every_pixel_of_a_large_picture_is_done_and_the_old_ones_stay()
    {
        var pixels = Enumerable.Range(0, 100_003 * 4).Select(at => (byte)(at % 4 == 2 ? 255 : 0)).ToArray();
        var seen = ColorVision.Simulate(pixels, ColorVision.NoColor);

        Assert.All(Enumerable.Range(0, 100_003), at => Assert.Equal(127, seen[at * 4]));
        Assert.Equal(255, pixels[2]);
    }
}
