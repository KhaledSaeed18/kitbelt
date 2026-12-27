using System.Text;

namespace Kitbelt.Tools.Base64;

/// <summary>A format of images that browsers know.</summary>
/// <param name="Type">How a web page calls it.</param>
/// <param name="Ending">With the dot.</param>
internal sealed record ImageKind(string Name, string Type, string Ending)
{
    public static readonly ImageKind Svg = new("SVG", "image/svg+xml", ".svg");

    /// <summary>By what the file starts with, because its name can be wrong.</summary>
    /// <returns>Null when it isn't an image that a web page can show.</returns>
    public static ImageKind? Of(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;

        return span switch
        {
            [0x89, (byte)'P', (byte)'N', (byte)'G', ..] => new("PNG", "image/png", ".png"),
            [0xFF, 0xD8, 0xFF, ..] => new("JPEG", "image/jpeg", ".jpg"),
            [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => new("GIF", "image/gif", ".gif"),
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] =>
                new("WebP", "image/webp", ".webp"),
            [_, _, _, _, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'a', (byte)'v', (byte)'i', (byte)'f' or (byte)'s', ..] =>
                new("AVIF", "image/avif", ".avif"),
            [0, 0, 1, 0, not 0, 0, ..] => new("ICO", "image/x-icon", ".ico"),
            [(byte)'B', (byte)'M', _, _, _, _, 0, 0, 0, 0, ..] => new("BMP", "image/bmp", ".bmp"),
            _ => IsSvg(TextBytes.Read(bytes[..Math.Min(bytes.Length, 4096)])?.Text) ? Svg : null,
        };
    }

    /// <summary>The start can hold a line about XML, a type and comments.</summary>
    public static bool IsSvg(string? text)
    {
        var start = text?.TrimStart();

        return start is not null
            && (start.StartsWith("<svg", StringComparison.OrdinalIgnoreCase)
                || (start.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) || start.StartsWith("<!", StringComparison.Ordinal))
                && start.Contains("<svg", StringComparison.OrdinalIgnoreCase));
    }
}
