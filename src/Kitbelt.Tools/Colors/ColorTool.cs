using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.ColorPicker;
using Kitbelt.Tools.ContrastCheck;

namespace Kitbelt.Tools.Colors;

/// <summary>Writes a color in every form that CSS knows.</summary>
public static partial class ColorTool
{
    private const string Form = "form";
    private const string All = "All of them";

    private static readonly (string Name, Func<Rgb, double, string> Write)[] Forms =
    [
        ("HEX", (color, alpha) => ColorText.Hex(color) + (alpha < 1 ? ((int)Math.Round(alpha * 255)).ToString("x2", CultureInfo.InvariantCulture) : "")),
        ("RGB", (color, alpha) => WithAlpha(ColorText.RedGreenBlue(color), alpha)),
        ("HSL", (color, alpha) => WithAlpha(ColorText.Hsl(color), alpha)),
        ("OKLCH", (color, alpha) => alpha < 1 ? $"{ColorText.Oklch(color)[..^1]} / {Share(alpha)})" : ColorText.Oklch(color)),
    ];

    // Every name of CSS is one in .NET as well, next to those for the colors of Windows.
    private static readonly Dictionary<Rgb, string> Names = Enum.GetValues<System.Drawing.KnownColor>()
        .Select(System.Drawing.Color.FromKnownColor)
        .Where(color => !color.IsSystemColor && color.A == 255)
        .GroupBy(color => new Rgb(color.R, color.G, color.B))
        .ToDictionary(same => same.Key, same => same.First().Name.ToLowerInvariant());

    private static readonly Dictionary<string, Rgb> ByName = Enum.GetValues<System.Drawing.KnownColor>()
        .Select(System.Drawing.Color.FromKnownColor)
        .Where(color => !color.IsSystemColor && color.A == 255)
        .ToDictionary(color => color.Name.ToLowerInvariant(), color => new Rgb(color.R, color.G, color.B));

    public static TextTool Tool { get; } = new()
    {
        Id = "color-formats",
        Command = "color",
        Name = "Color formats",
        Description = "Convert HEX, RGB, HSL and OKLCH",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE790",
        OtherWords = ["hex color", "hsl", "oklch", "css color", "convert color"],
        InputHint = "Type or paste a color, such as #0a7d5a or teal",
        Options = [new(Form, "Show", [All, .. Forms.Select(form => form.Name)])],
        KeepLines = true,
        Fits = text => LooksLikeColor().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(@"\A\s*(#([0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})|(rgb|hsl|oklch)a?\([^()\n]+\))\s*;?\s*\z", RegexOptions.IgnoreCase)]
    private static partial Regex LooksLikeColor();

    private static TextResult Run(TextInput input)
    {
        var form = Forms.FirstOrDefault(one => one.Name == input.Options[Form]);
        var written = new List<string>();
        var start = 0;

        foreach (var line in input.Text.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                if (Read(line) is not var (color, alpha))
                {
                    return new("")
                    {
                        Problem = new("This isn't a color. Try #0a7d5a, rgb(10, 125, 90), hsl(162, 85%, 26%) or a name of CSS.", start + line.Length - line.TrimStart().Length),
                    };
                }

                written.Add(form.Write is null ? Describe(color, alpha) : form.Write(color, alpha));
            }

            start += line.Length + 1;
        }

        return written.Count == 0 ? TextResult.Empty
            : new(string.Join(form.Write is null ? "\n\n" : "\n", written)) { Note = written.Count == 1 ? null : $"{written.Count} colors" };
    }

    private static string Describe(Rgb color, double alpha)
    {
        var lines = Forms.Select(form => $"{form.Name,-7}{form.Write(color, alpha)}").ToList();

        if (alpha == 1 && Names.TryGetValue(color, out var name))
        {
            lines.Add($"{"Name",-7}{name}");
        }

        return string.Join('\n', lines);
    }

    /// <summary>One color, also as a whole line of CSS such as "color: #777;". With how much of it covers what is behind.</summary>
    private static (Rgb Color, double Alpha)? Read(string line)
    {
        var text = Property().Replace(line.Trim(), "").TrimEnd(';', ',', ' ').Trim('"', '\'').Trim();

        if (ByName.TryGetValue(text.ToLowerInvariant().Replace("grey", "gray"), out var named))
        {
            return (named, 1);
        }

        if (HexWithAlpha().Match(text) is { Success: true } hex)
        {
            var digits = hex.Groups["alpha"].Value;
            return Rgb.FromHex(hex.Groups["color"].Value) is { } color
                ? (color, Convert.ToInt32(digits.Length == 1 ? digits + digits : digits, 16) / 255.0) : null;
        }

        var alpha = 1.0;

        if (Alpha().Match(text) is { Success: true } parts)
        {
            // rgba() can also have none.
            var number = parts.Groups["alpha"] is { Success: true, Value: var typed } ? typed : "1";
            alpha = double.Parse(number.TrimEnd('%'), CultureInfo.InvariantCulture) / (number.EndsWith('%') ? 100 : 1);
            text = $"{parts.Groups["kind"].Value}({parts.Groups["color"].Value})";
        }

        return alpha <= 1 && TypedColors.Read(text) is [var one] ? (one, alpha) : null;
    }

    private static string WithAlpha(string color, double alpha) =>
        alpha < 1 ? $"{color[..3]}a{color[3..^1]}, {Share(alpha)})" : color;

    /// <summary>Two digits are enough, unless they would give another color back.</summary>
    private static string Share(double alpha)
    {
        var rounded = Math.Round(alpha, 2);
        return (Math.Round(rounded * 255) == Math.Round(alpha * 255) ? rounded : Math.Round(alpha, 3)).ToString(CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"\A[\w-]+\s*:\s*")]
    private static partial Regex Property();

    [GeneratedRegex(@"\A#(?:(?<color>[0-9a-f]{3})(?<alpha>[0-9a-f])|(?<color>[0-9a-f]{6})(?<alpha>[0-9a-f]{2}))\z", RegexOptions.IgnoreCase)]
    private static partial Regex HexWithAlpha();

    /// <summary>The fourth value, or what stands behind a slash.</summary>
    [GeneratedRegex(
        @"\A(?<kind>rgb|hsl|oklch)a?\(\s*(?<color>[^\s,/]+(?:[\s,]+[^\s,/]+){2})(?:\s*[,/]\s*(?<alpha>(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+)%?))?\s*\)\z",
        RegexOptions.IgnoreCase)]
    private static partial Regex Alpha();
}
