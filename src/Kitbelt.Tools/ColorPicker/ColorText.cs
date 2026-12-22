using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.ColorPicker;

/// <summary>Writes a color the way CSS reads it, and reads it back.</summary>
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

    /// <param name="hue">In degrees. After a full circle it starts again.</param>
    /// <param name="saturation">From 0 to 1, as is the lightness.</param>
    public static Rgb FromHsl(double hue, double saturation, double lightness)
    {
        // https://www.w3.org/TR/css-color-4/#hsl-to-rgb
        return new(Part(0), Part(8), Part(4));

        byte Part(int at)
        {
            var place = (((at + (hue / 30)) % 12) + 12) % 12;
            var range = saturation * Math.Min(lightness, 1 - lightness);
            return Byte(lightness - (range * Math.Max(-1, Math.Min(Math.Min(place - 3, 9 - place), 1))));
        }
    }

    /// <summary>A color that the screen can't show becomes the closest one for each of red, green and blue.</summary>
    /// <param name="lightness">From 0 to 1.</param>
    /// <param name="hue">In degrees.</param>
    public static Rgb FromOklch(double lightness, double chroma, double hue)
    {
        var a = chroma * Math.Cos(hue * Math.PI / 180);
        var b = chroma * Math.Sin(hue * Math.PI / 180);
        var l = Math.Pow(lightness + (0.3963377774 * a) + (0.2158037573 * b), 3);
        var m = Math.Pow(lightness - (0.1055613458 * a) - (0.0638541728 * b), 3);
        var s = Math.Pow(lightness - (0.0894841775 * a) - (1.2914855480 * b), 3);

        return new(
            Shown((4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s)),
            Shown((-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s)),
            Shown((-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s)));

        static byte Shown(double value) =>
            Byte(value <= 0.0031308 ? value * 12.92 : (1.055 * Math.Pow(value, 1 / 2.4)) - 0.055);
    }

    /// <param name="part">From 0 to 1. The tiny bit makes a half that isn't exact go up as well.</param>
    private static byte Byte(double part) => (byte)Math.Clamp(Round((part * 255) + 1e-9), 0, 255);

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static double Linear(byte part)
    {
        var value = part / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
