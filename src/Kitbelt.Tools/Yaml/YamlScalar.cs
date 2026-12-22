using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Yaml;

/// <summary>
/// Decides what a YAML value without quotes is, by the core schema of YAML 1.2. So "no" is a text, and
/// not false as in old versions.
/// </summary>
internal static partial class YamlScalar
{
    public static JsonItem Read(string value) => value switch
    {
        "" or "~" or "null" or "Null" or "NULL" => new JsonItem(JsonKind.Null),
        "true" or "True" or "TRUE" => new JsonItem(JsonKind.True),
        "false" or "False" or "FALSE" => new JsonItem(JsonKind.False),
        _ => Number(value) is { } number ? new JsonItem(JsonKind.Number, number) : Text(value),
    };

    public static JsonItem Text(string value) => new(JsonKind.Text, Escape(value)) { Text = value };

    /// <summary>The text the way it has to be written between the quotes of JSON.</summary>
    public static string Escape(string value)
    {
        var text = new StringBuilder(value.Length);

        foreach (var letter in value)
        {
            _ = letter switch
            {
                '"' => text.Append("\\\""),
                '\\' => text.Append(@"\\"),
                '\n' => text.Append(@"\n"),
                '\r' => text.Append(@"\r"),
                '\t' => text.Append(@"\t"),
                '\b' => text.Append(@"\b"),
                '\f' => text.Append(@"\f"),
                < ' ' => text.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}"),
                _ => text.Append(letter),
            };
        }

        return text.ToString();
    }

    // Turning more digits than this into decimal ones takes long, and nobody counts that far. It stays a text.
    private const int MaxHexDigits = 1000;

    /// <summary>The number as JSON writes it, with the same digits where that is possible.</summary>
    private static string? Number(string value)
    {
        if (JsonNumber().IsMatch(value))
        {
            return value;
        }

        if (value.Length <= MaxHexDigits && HexOrOctal().IsMatch(value))
        {
            // The 0 in front keeps the number above zero.
            var number = value[1] == 'x'
                ? BigInteger.Parse("0" + value[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
                : BigInteger.Parse(
                    "0" + string.Concat(value.Skip(2).Select(digit => Convert.ToString(digit - '0', 2).PadLeft(3, '0'))),
                    NumberStyles.AllowBinarySpecifier,
                    CultureInfo.InvariantCulture);
            return number.ToString(CultureInfo.InvariantCulture);
        }

        if (YamlNumber().Match(value) is not { Success: true } parts)
        {
            return null;
        }

        // JSON wants a digit on both sides of the point, and neither a plus nor zeros at the start.
        var whole = parts.Groups["whole"].Value.TrimStart('0');
        var rest = parts.Groups["rest"].Value;

        return string.Concat(
            value[0] == '-' ? "-" : "",
            whole.Length == 0 ? "0" : whole,
            rest.Length > 0 ? "." + rest : "",
            parts.Groups["power"].Value);
    }

    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][-+]?[0-9]+)?\z")]
    private static partial Regex JsonNumber();

    [GeneratedRegex(@"^(0x[0-9a-fA-F]+|0o[0-7]+)\z")]
    private static partial Regex HexOrOctal();

    [GeneratedRegex(@"^[-+]?(?=\.?[0-9])(?<whole>[0-9]*)(\.(?<rest>[0-9]*))?(?<power>[eE][-+]?[0-9]+)?\z")]
    private static partial Regex YamlNumber();
}
