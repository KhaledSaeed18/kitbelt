using System.Globalization;

namespace Kitbelt.Core;

/// <summary>A color as the screen shows it.</summary>
public readonly record struct Rgb(byte Red, byte Green, byte Blue)
{
    /// <summary>Reads #d9634a or #d64, with or without the #. Null when it is something else.</summary>
    public static Rgb? FromHex(string text)
    {
        var digits = text.Trim().TrimStart('#');

        if (digits.Length == 3)
        {
            digits = string.Concat(digits.Select(digit => new string(digit, 2)));
        }

        return digits.Length == 6
            && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var number)
            ? new Rgb((byte)(number >> 16), (byte)(number >> 8), (byte)number)
            : null;
    }

    /// <summary>
    /// How well one can be read on the other, from 1 to 21. Text needs 4.5. As in
    /// https://www.w3.org/TR/WCAG22/#dfn-contrast-ratio.
    /// </summary>
    public static double Contrast(Rgb one, Rgb other)
    {
        var (first, second) = (one.Luminance, other.Luminance);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    /// <param name="part">How much of the other color, from 0 to 1.</param>
    public Rgb Mix(Rgb other, double part)
    {
        return new(Between(Red, other.Red), Between(Green, other.Green), Between(Blue, other.Blue));

        byte Between(byte from, byte to) => (byte)Math.Round(from + ((to - from) * part));
    }

    private double Luminance =>
        (0.2126 * Linear(Red)) + (0.7152 * Linear(Green)) + (0.0722 * Linear(Blue));

    private static double Linear(byte part)
    {
        var value = part / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
