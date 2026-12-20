using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.ColorPicker;

/// <summary>Writes a color the way CSS reads it.</summary>
internal static class ColorText
{
    public static string Hex(Rgb color) => $"#{color.Red:x2}{color.Green:x2}{color.Blue:x2}";

    public static string RedGreenBlue(Rgb color) => $"rgb({color.Red}, {color.Green}, {color.Blue})";

    public static string Hsl(Rgb color)
    {
        double red = color.Red / 255.0, green = color.Green / 255.0, blue = color.Blue / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var range = max - min;
        var lightness = (max + min) / 2;
        var saturation = range == 0 ? 0 : range / (1 - Math.Abs((2 * lightness) - 1));
        var hue = range == 0 ? 0
            : max == red ? ((green - blue) / range) + (green < blue ? 6 : 0)
            : max == green ? ((blue - red) / range) + 2
            : ((red - green) / range) + 4;

        // A hue just under 360 rounds to a full circle, which is 0 again.
        return $"hsl({Round(hue * 60) % 360}, {Round(saturation * 100)}%, {Round(lightness * 100)}%)";
    }

    /// <summary>With enough digits to get exactly the same color back.</summary>
    public static string Oklch(Rgb color)
    {
        // The numbers are from https://bottosson.github.io/posts/oklab/.
        double red = Linear(color.Red), green = Linear(color.Green), blue = Linear(color.Blue);
        var l = Math.Cbrt((0.4122214708 * red) + (0.5363325363 * green) + (0.0514459929 * blue));
        var m = Math.Cbrt((0.2119034982 * red) + (0.6806995451 * green) + (0.1073969566 * blue));
        var s = Math.Cbrt((0.0883024619 * red) + (0.2817188376 * green) + (0.6299787005 * blue));

        var lightness = (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s);
        var a = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
        var b = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);
        var chroma = Math.Round(Math.Sqrt((a * a) + (b * b)), 5);

        // A gray has no hue. What is left of one is only a rounding error.
        var hue = chroma == 0 ? 0 : Math.Round(((Math.Atan2(b, a) * 180 / Math.PI) + 360) % 360, 2) % 360;

        return string.Create(
            CultureInfo.InvariantCulture, $"oklch({Math.Round(lightness * 100, 2)}% {chroma} {hue})");
    }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static double Linear(byte part)
    {
        var value = part / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
