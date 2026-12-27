using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.Qr;

/// <summary>Turns a text, a link or the sign-in of a Wi-Fi into a QR code.</summary>
public static class QrTool
{
    // Without this much light space around it, some phones don't find it.
    private const int Margin = 4;

    private const string For = "for";
    private const string Repair = "repair";
    private const string Size = "size";
    private const string Wifi = "Wi-Fi: its name, then its password on the next line";

    public static TextTool Tool { get; } = new()
    {
        Id = "qr-codes",
        Command = "qr",
        Name = "QR codes",
        Description = "Turn a link or a text into a QR code",
        Group = ToolGroups.Text,
        Section = "Generate",
        Icon = "\uED14",
        OtherWords = ["barcode", "scan code", "wifi code"],
        InputHint = "Type a link or a text. To read a code on your screen, use Text from screen",
        Options =
        [
            new(For, "What it is", "A link or a text", Wifi),
            new(Repair, "Can be damaged or covered", "Up to 15%", "Up to 7%, for the smallest code", "Up to 25%", "Up to 30%, with room for a logo"),
            new(Size, "Size of the image", "512 pixels", "256 pixels", "1024 pixels", "2048 pixels") { IsOnlyForApp = true },
        ],
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        var text = input.Text.TrimEnd('\r', '\n');

        if (text.Length == 0)
        {
            return TextResult.Empty;
        }

        var level = input.Options[Repair] switch
        {
            "Up to 15%" => QrLevel.Medium,
            "Up to 25%" => QrLevel.Quartile,
            "Up to 30%, with room for a logo" => QrLevel.High,
            _ => QrLevel.Low,
        };

        if (QrCode.Of(input.Options[For] == Wifi ? WifiText(text) : text, level) is not { } code)
        {
            return new("") { Problem = new("This is too long for a QR code. Up to about 2,900 letters fit, and fewer when more of it can be damaged.", 0) { IsAboutAll = true } };
        }

        var pixels = int.Parse(input.Options[Size].Split(' ')[0]);

        return new(InBlocks(code))
        {
            Note = $"{code.Size} × {code.Size}",
            Picture = Draw(code, pixels),
        };
    }

    /// <summary>The way phones know it. Some characters have a meaning there and need a \ in front.</summary>
    internal static string WifiText(string typed)
    {
        var lines = typed.ReplaceLineEndings("\n").Split('\n', 2);
        var name = Escape(lines[0]);

        return lines.Length < 2 || lines[1].Length == 0 ? $"WIFI:T:nopass;S:{name};;" : $"WIFI:T:WPA;S:{name};P:{Escape(lines[1])};;";

        static string Escape(string text) =>
            string.Concat(text.Select(character => character is '\\' or ';' or ',' or ':' or '"' ? $"\\{character}" : $"{character}"));
    }

    /// <summary>
    /// For a terminal, with two squares in each character. The light ones are drawn, because most terminals are dark.
    /// </summary>
    private static string InBlocks(QrCode code)
    {
        var blocks = new StringBuilder();

        for (var y = -Margin / 2; y < code.Size + (Margin / 2); y += 2)
        {
            for (var x = -Margin / 2; x < code.Size + (Margin / 2); x++)
            {
                blocks.Append((IsLight(x, y), IsLight(x, y + 1)) switch
                {
                    (true, true) => '█',
                    (true, false) => '▀',
                    (false, true) => '▄',
                    _ => ' ',
                });
            }

            blocks.Append('\n');
        }

        return blocks.ToString().TrimEnd('\n');

        bool IsLight(int x, int y) => y < code.Size + (Margin / 2) && !IsDark(code, x, y);
    }

    /// <param name="most">The code is as large as it can be up to this, so that all its squares have the same size.</param>
    private static Picture Draw(QrCode code, int most)
    {
        var squares = code.Size + (Margin * 2);
        var square = Math.Max(1, most / squares);
        var side = squares * square;
        var pixels = new byte[side * side * 4];

        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var color = IsDark(code, (x / square) - Margin, (y / square) - Margin) ? (byte)0 : byte.MaxValue;
                pixels.AsSpan(((y * side) + x) * 4, 3).Fill(color);
                pixels[(((y * side) + x) * 4) + 3] = byte.MaxValue;
            }
        }

        return new("QR code", pixels, side, side);
    }

    private static bool IsDark(QrCode code, int x, int y) =>
        x >= 0 && y >= 0 && x < code.Size && y < code.Size && code[x, y];
}
