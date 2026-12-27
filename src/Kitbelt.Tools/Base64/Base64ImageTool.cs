using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Base64;

/// <summary>Writes an image as Base64, for a web page without a file next to it, and turns it back.</summary>
public static partial class Base64ImageTool
{
    // As Base64 it is a third longer, and no page wants that much text.
    private const int MostBytes = 20 * 1024 * 1024;

    private const string As = "as";
    private const string Address = "An address, data:image/png;base64,…";
    private const string Only = "Only the Base64";
    private const string Html = "HTML, <img src=\"…\">";
    private const string Css = "CSS, url(\"…\")";
    private const string Markdown = "Markdown, ![](…)";

    public static TextTool Tool { get; } = new()
    {
        Id = "base64-images",
        Name = "Base64 images",
        Description = "Turn an image into Base64 and back",
        Group = ToolGroups.Text,
        Section = "Encode and decode",
        Icon = "\uEB9F",
        OtherWords = ["data uri", "inline image", "image to base64"],
        InputHint = "Drop an image here, or paste its path, or an image as Base64",
        Options = [new(As, "Write an image as", Address, Only, Html, Css, Markdown)],
        TakesBytes = true,
        OpensFiles = true,
        Fits = text => text.AsSpan(0, Math.Min(text.Length, 4096)).Contains("data:image/", StringComparison.OrdinalIgnoreCase),
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        try
        {
            if (input.Data is { } piped)
            {
                var bytes = ReadAll(piped);
                return ImageKind.Of(bytes) is { } known
                    ? Encode(bytes, known, input.Options[As])
                    : Decode(TextBytes.Read(bytes)?.Text ?? throw new Base64Mistake("This isn't an image that a web page can show."));
            }

            var text = input.Text.Trim();

            if (text.Length == 0)
            {
                return TextResult.Empty;
            }

            if (TypedFile.In(text) is { } file)
            {
                using var data = TypedFile.OpenShared(file);
                var bytes = ReadAll(data);
                return ImageKind.Of(bytes) is { } known
                    ? Encode(bytes, known, input.Options[As])
                    : throw new Base64Mistake($"{file.Name} isn't an image that a web page can show.");
            }

            return ImageKind.IsSvg(text) ? Encode(Encoding.UTF8.GetBytes(text), ImageKind.Svg, input.Options[As]) : Decode(text);
        }
        catch (Base64Mistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position ?? 0) { IsAboutAll = mistake.Position is null } };
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return new("") { Problem = new($"The file can't be read. {problem.Message}", 0) { IsAboutAll = true } };
        }
    }

    private static byte[] ReadAll(Stream data)
    {
        using var all = new MemoryStream();
        var part = new byte[81920];

        while (data.Read(part) is > 0 and var count)
        {
            all.Write(part, 0, count);

            if (all.Length > MostBytes)
            {
                throw new Base64Mistake($"This is too large. It can have up to {ByteText.Of(MostBytes)}.");
            }
        }

        return all.ToArray();
    }

    private static TextResult Encode(byte[] bytes, ImageKind kind, string way)
    {
        var base64 = Convert.ToBase64String(bytes);
        var address = $"data:{kind.Type};base64,{base64}";

        return new(way switch
        {
            Only => base64,
            Html => $"<img src=\"{address}\" alt=\"\">",
            Css => $"url(\"{address}\")",
            Markdown => $"![]({address})",
            _ => address,
        })
        {
            Note = $"{kind.Name}, {ByteText.Of(bytes.Length)}",
        };
    }

    /// <summary>The image can also be in the middle of some code.</summary>
    private static TextResult Decode(string text)
    {
        var inside = InsideCode().Match(text);
        var place = inside.Success ? inside.Index : 0;
        var written = inside.Success ? inside.Value : text;

        if (PlainSvg().Match(written) is { Success: true } plain)
        {
            var svg = Uri.UnescapeDataString(plain.Groups["svg"].Value);
            return ImageKind.IsSvg(svg) ? new(svg) { Note = "SVG" } : throw new Base64Mistake("This isn't an image.");
        }

        byte[] bytes;

        try
        {
            bytes = Base64Reader.Read(written).Bytes;
        }
        catch (Base64Mistake mistake) when (mistake.Position is { } position)
        {
            throw new Base64Mistake(mistake.Message, place + position);
        }

        if (ImageKind.Of(bytes) is not { } kind)
        {
            throw new Base64Mistake(TextBytes.KindOf(bytes) is { } other
                ? $"This is {other}, and not an image."
                : "This is Base64, but not of an image. Base64 text can read it.");
        }

        // An SVG is a text itself.
        return kind == ImageKind.Svg
            ? new(TextBytes.Read(bytes)!.Text) { Note = $"SVG, {ByteText.Of(bytes.Length)}" }
            : new($"{kind.Name}, {ByteText.Of(bytes.Length)}")
            {
                Note = $"{kind.Name}, {ByteText.Of(bytes.Length)}",
                PictureFile = new(bytes, kind.Ending),
            };
    }

    [GeneratedRegex("""data:image/[^"'()<>\s]+""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsideCode();

    [GeneratedRegex(@"\Adata:image/svg\+xml(;(charset=)?utf-?8)?,(?<svg>.+)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainSvg();
}
