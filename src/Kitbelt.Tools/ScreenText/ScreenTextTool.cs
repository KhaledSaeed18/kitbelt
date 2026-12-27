using Kitbelt.Core;
using Kitbelt.Tools.Qr;

namespace Kitbelt.Tools.ScreenText;

/// <summary>Copies text that can't be selected, such as in a picture or a video.</summary>
public static class ScreenTextTool
{
    private const string Breaks = "breaks";
    private const string Paragraph = "One paragraph";

    public static ScreenTool Tool { get; } = new()
    {
        Id = "screen-text",
        Name = "Text from screen",
        Description = "Copy text out of a picture, video or window",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uE8FE",
        OtherWords =
        [
            "ocr", "extract text", "copy text from image", "recognize text", "read text from image",
            "text from picture", "scan text", "read qr code", "qr reader",
        ],
        Options = [new(Breaks, "Line breaks", ["As on the screen", Paragraph])],
        Start = "Copy text",
        Hint = "Drag over the text, or click two corners around it. The text is copied. A QR code is read too.",
        Aim = ScreenAim.Area,
        Read = (spot, _) => new(spot.Area is null ? "Drag over the text" : "The text in the frame"),
        ReadText = Read,
        ReadPicture = ReadCodes,
    };

    /// <summary>A QR code in the frame is what the user wants, and not the words around it.</summary>
    private static ScreenResult? ReadCodes(byte[] pixels, int width, int height) =>
        QrFinder.Read(pixels, width, height) is { Count: > 0 } codes ? new(string.Join('\n', codes)) { IsLong = true, Remark = "From a QR code" } : null;

    private static ScreenResult Read(IReadOnlyList<ScreenLine> lines, IReadOnlyDictionary<string, string> options)
    {
        var rows = TextRows.From(lines);

        return rows.Count == 0
            ? new("") { Problem = "No text found there. Large and clear letters work best." }
            : new(options[Breaks] == Paragraph ? string.Join(' ', rows).Replace('\t', ' ') : string.Join('\n', rows)) { IsLong = true };
    }
}
