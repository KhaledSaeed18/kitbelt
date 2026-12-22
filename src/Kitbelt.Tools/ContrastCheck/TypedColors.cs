using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.ColorPicker;

namespace Kitbelt.Tools.ContrastCheck;

/// <summary>Reads colors the way CSS writes them.</summary>
internal static partial class TypedColors
{
    // What may stand around two colors, such as in "color: #777; background: #fff".
    private static readonly HashSet<string> Around = ["on", "and", "over", "color", "text", "foreground", "background"];

    /// <summary>
    /// All colors in the text. Null when there is anything in it that isn't understood, because a color that is
    /// only half read gives a wrong answer that looks right.
    /// </summary>
    public static IReadOnlyList<Rgb>? Read(string typed)
    {
        var colors = new List<Rgb>();

        foreach (Match match in Colors().Matches(typed))
        {
            if (ToColor(match) is not { } color)
            {
                return null;
            }

            colors.Add(color);
        }

        var others = Words().Matches(Colors().Replace(typed, " "));
        return others.All(word => Around.Contains(word.Value.ToLowerInvariant())) ? colors : null;
    }

    private static Rgb? ToColor(Match match)
    {
        if (match.Groups["hex"] is { Success: true, Value: var hex })
        {
            // Without a #, three letters can also be a word, such as add or bad.
            var isWord = !match.Value.StartsWith('#') && hex.Length == 3 && hex.All(char.IsLetter) && hex.Distinct().Count() > 1;
            return isWord ? null : Rgb.FromHex(hex);
        }

        return match.Value.ToLowerInvariant() switch
        {
            "black" => new(0, 0, 0),
            "white" => new(255, 255, 255),
            _ => ToColor(match.Groups["kind"].Value.ToLowerInvariant(), [.. match.Groups["part"].Captures.Select(part => new Part(part.Value))]),
        };
    }

    private static Rgb? ToColor(string kind, Part[] parts) =>
        (kind, parts) switch
        {
            ("rgb", [{ Unit: "", Number: >= 0 and <= 255 } red, { Unit: "", Number: >= 0 and <= 255 } green, { Unit: "", Number: >= 0 and <= 255 } blue]) =>
                new((byte)Math.Round(red.Number), (byte)Math.Round(green.Number), (byte)Math.Round(blue.Number)),
            ("hsl", [{ Unit: "" or "deg" } hue, { Unit: "" or "%", Number: >= 0 and <= 100 } saturation, { Unit: "" or "%", Number: >= 0 and <= 100 } lightness]) =>
                ColorText.FromHsl(hue.Number, saturation.Number / 100, lightness.Number / 100),
            ("oklch", [{ Unit: "" or "%", Share: >= 0 and <= 1 } lightness, { Unit: "" or "%", Number: >= 0 } chroma, { Unit: "" or "deg" } hue]) =>
                // 100% of chroma is 0.4: https://www.w3.org/TR/css-color-4/#specifying-oklab-oklch
                ColorText.FromOklch(lightness.Share, chroma.Unit == "%" ? chroma.Share * 0.4 : chroma.Number, hue.Number),
            _ => null,
        };

    /// <summary>A number with what stands behind it.</summary>
    private readonly record struct Part(double Number, string Unit)
    {
        public Part(string text) : this(
            double.Parse(text.TrimEnd('%', 'd', 'e', 'g', 'D', 'E', 'G'), CultureInfo.InvariantCulture),
            text.EndsWith('%') ? "%" : text.EndsWith("deg", StringComparison.OrdinalIgnoreCase) ? "deg" : "")
        {
        }

        public double Share => Unit == "%" ? Number / 100 : Number;
    }

    [GeneratedRegex(
        @"(?<![\w#])(?:#?(?<hex>[0-9a-f]{6}|[0-9a-f]{3})|black|white)(?!\w)"
        + @"|(?<!\w)(?<kind>rgb|hsl|oklch)\(\s*(?<part>-?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+)(?:%|deg)?)(?:[\s,]+(?<part>-?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+)(?:%|deg)?)){2}\s*\)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Colors();

    [GeneratedRegex(@"[\w#%()]+")]
    private static partial Regex Words();
}
