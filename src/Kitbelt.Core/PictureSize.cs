using System.Globalization;

namespace Kitbelt.Core;

/// <summary>The size an image should get. Width and height always belong together, so nothing gets distorted.</summary>
public readonly record struct PictureSize(int Width, int Height)
{
    /// <summary>Reads a width such as 640, 640 px or 50%. Null when it is something else.</summary>
    public static PictureSize? FromWidth(string text, Picture picture) =>
        Read(text, picture.Width) is { } width ? new(width, Other(width, picture.Width, picture.Height)) : null;

    public static PictureSize? FromHeight(string text, Picture picture) =>
        Read(text, picture.Height) is { } height ? new(Other(height, picture.Height, picture.Width), height) : null;

    public bool IsTooLarge => (long)Width * Height > Picture.MostPixels;

    private static int? Read(string text, int before)
    {
        var typed = text.Trim();
        var isPart = typed.EndsWith('%');
        var number = isPart ? typed[..^1]
            : typed.EndsWith("px", StringComparison.OrdinalIgnoreCase) ? typed[..^2]
            : typed;

        // A comma is a decimal sign for many, and never needed for a size.
        if (!double.TryParse(number.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || value <= 0
            || (!isPart && value != Math.Floor(value)))
        {
            return null;
        }

        return AsSize(isPart ? before * value / 100 : value);
    }

    private static int Other(int now, int before, int other) => AsSize((double)other * now / before);

    private static int AsSize(double size) => (int)Math.Clamp(Math.Round(size), 1, Picture.MostPixels);
}
