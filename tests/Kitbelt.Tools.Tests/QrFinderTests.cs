using Kitbelt.Core;
using Kitbelt.Tools.Qr;
using Kitbelt.Tools.ScreenText;

namespace Kitbelt.Tools.Tests;

public class QrFinderTests
{
    private const string Link = "https://example.com/path?q=1";

    [Theory]
    [InlineData(Link)]
    [InlineData("0012")]
    [InlineData("HELLO WORLD")]
    [InlineData("Grüße, 你好 🎉")]
    [InlineData("two\nlines")]
    [InlineData("WIFI:T:WPA;S:home;P:secret;;")]
    public void Reads_what_the_tool_makes(string text) => Assert.Equal([text], Read(QrTool.Tool.With(text).Picture!));

    /// <summary>Each size and each level of repair.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(400)]
    [InlineData(1200)]
    public void Reads_large_ones(int length)
    {
        var text = string.Concat(Enumerable.Range(0, length).Select(at => (char)('a' + (at * 7 % 26))));

        foreach (var level in Enum.GetValues<QrLevel>())
        {
            Assert.Equal([text], Read(Draw(QrCode.Of(text, level)!, 4)));
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(15)]
    public void Reads_any_size_on_the_screen(int square) => Assert.Equal([Link], Read(Draw(QrCode.Of(Link, QrLevel.Medium)!, square)));

    [Theory]
    [InlineData(3)]
    [InlineData(12)]
    [InlineData(30)]
    [InlineData(45)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(251)]
    public void Reads_a_turned_one(double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);

        Assert.Equal([Link], Read(Look(Draw(QrCode.Of(Link, QrLevel.Medium)!, 8), 640, 640, (x, y) => ((x * cos) - (y * sin), (x * sin) + (y * cos)))));
    }

    /// <summary>The farther side is smaller, as in a photo that wasn't taken from the front.</summary>
    [Theory]
    [InlineData(0.0004)]
    [InlineData(0.0008)]
    public void Reads_one_from_the_side(double tilt) => Assert.Equal(
        [Link],
        Read(Look(Draw(QrCode.Of(Link, QrLevel.Medium)!, 10), 700, 700, (x, y) => (x / (1 - (tilt * x)), y / (1 - (tilt * x))))));

    [Fact]
    public void Reads_light_on_dark()
    {
        var picture = Draw(QrCode.Of(Link, QrLevel.Medium)!, 5);

        Assert.Equal([Link], Read(picture with { Pixels = Array.ConvertAll(picture.Pixels, value => (byte)(255 - value)) }));
    }

    [Fact]
    public void Reads_weak_colors()
    {
        var picture = Draw(QrCode.Of(Link, QrLevel.Medium)!, 5);

        Assert.Equal([Link], Read(picture with { Pixels = Array.ConvertAll(picture.Pixels, value => value == 0 ? (byte)150 : (byte)190) }));
    }

    [Fact]
    public void Reads_one_with_a_shadow()
    {
        var picture = Draw(QrCode.Of(Link, QrLevel.Medium)!, 6);
        var pixels = picture.Pixels.Select((value, at) => (byte)(value * (0.25 + (0.75 * (at / 4 % picture.Width) / picture.Width)) + 10)).ToArray();

        Assert.Equal([Link], Read(picture with { Pixels = pixels }));
    }

    [Fact]
    public void Reads_one_with_a_picture_in_the_middle()
    {
        var picture = Draw(QrCode.Of(Link, QrLevel.High)!, 6);
        var pixels = (byte[])picture.Pixels.Clone();
        var (from, to) = (picture.Width * 43 / 100, picture.Width * 57 / 100);

        for (var y = from; y < to; y++)
        {
            for (var x = from; x < to; x++)
            {
                pixels.AsSpan(((y * picture.Width) + x) * 4, 3).Fill((byte)(x * y % 251));
            }
        }

        Assert.Equal([Link], Read(picture with { Pixels = pixels }));
    }

    [Fact]
    public void Reads_several_at_once()
    {
        var (first, second) = (Draw(QrCode.Of("first", QrLevel.Medium)!, 5), Draw(QrCode.Of("second", QrLevel.Medium)!, 5));
        var width = first.Width + second.Width;
        var pixels = new byte[width * first.Height * 4];

        for (var y = 0; y < first.Height; y++)
        {
            first.Pixels.AsSpan(y * first.Width * 4, first.Width * 4).CopyTo(pixels.AsSpan(y * width * 4));
            second.Pixels.AsSpan(y * second.Width * 4, second.Width * 4).CopyTo(pixels.AsSpan(((y * width) + first.Width) * 4));
        }

        Assert.Equal(["first", "second"], QrFinder.Read(pixels, width, first.Height).Order());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(40, 3)]
    [InlineData(600, 400)]
    public void Finds_nothing_where_there_is_none(int width, int height)
    {
        var random = new Random(7);
        var noise = new byte[width * height * 4];
        random.NextBytes(noise);

        Assert.Empty(QrFinder.Read(noise, width, height));
        Assert.Empty(QrFinder.Read(new byte[width * height * 4], width, height));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(10)]
    [InlineData(30)]
    public void Mends_up_to_half_as_many_bytes_as_were_added(int each)
    {
        var random = new Random(each);

        for (var turn = 0; turn < 50; turn++)
        {
            // The first version with the lowest level has 19 bytes in one block, and 7 to repair them.
            var right = new byte[60 + each];
            random.NextBytes(right.AsSpan(0, 60));
            Complete(right, each);
            var wrong = (byte[])right.Clone();

            foreach (var at in Enumerable.Range(0, right.Length).OrderBy(_ => random.Next()).Take(random.Next((each / 2) + 1)))
            {
                wrong[at] ^= (byte)random.Next(1, 256);
            }

            Assert.True(QrRepair.Mend(wrong, each));
            Assert.Equal(right, wrong);
        }
    }

    [Fact]
    public void Text_from_screen_prefers_a_code()
    {
        var picture = Draw(QrCode.Of(Link, QrLevel.Medium)!, 5);
        var result = ScreenTextTool.Tool.ReadPicture!(picture.Pixels, picture.Width, picture.Height)!;

        Assert.Equal((Link, "From a QR code"), (result.Text, result.Remark));
        Assert.Null(ScreenTextTool.Tool.ReadPicture!(new byte[400], 10, 10));
    }

    private static IReadOnlyList<string> Read(Picture picture) => QrFinder.Read(picture.Pixels, picture.Width, picture.Height);

    /// <summary>The rest of a division, which is what the bytes for the repair are.</summary>
    private static void Complete(byte[] block, int each)
    {
        byte[] divisor = [1];

        for (byte step = 0, root = 1; step < each; step++, root = QrCorrection.Multiply(root, 2))
        {
            var next = new byte[divisor.Length + 1];

            for (var at = 0; at < divisor.Length; at++)
            {
                next[at] ^= divisor[at];
                next[at + 1] ^= QrCorrection.Multiply(divisor[at], root);
            }

            divisor = next;
        }

        var rest = (byte[])block.Clone();
        Array.Clear(rest, block.Length - each, each);

        for (var at = 0; at < block.Length - each; at++)
        {
            var factor = rest[at];

            for (var step = 0; step < divisor.Length; step++)
            {
                rest[at + step] ^= QrCorrection.Multiply(divisor[step], factor);
            }
        }

        rest.AsSpan(block.Length - each).CopyTo(block.AsSpan(block.Length - each));
    }

    private static Picture Draw(QrCode code, int square)
    {
        var width = (code.Size + 8) * square;
        var pixels = new byte[width * width * 4];

        for (var at = 0; at < width * width; at++)
        {
            var (x, y) = ((at % width / square) - 4, (at / width / square) - 4);
            var isDark = x >= 0 && y >= 0 && x < code.Size && y < code.Size && code[x, y];
            pixels.AsSpan(at * 4, 4).Fill(isDark ? (byte)0 : (byte)255);
        }

        return new("code", pixels, width, width);
    }

    /// <summary>The picture from another place, with the middle of both in the same place and soft edges.</summary>
    /// <param name="from">Where a pixel of the new one comes from, both counted from the middle.</param>
    private static Picture Look(Picture picture, int width, int height, Func<double, double, (double X, double Y)> from)
    {
        var pixels = new byte[width * height * 4];

        for (var at = 0; at < width * height; at++)
        {
            var sum = 0;

            for (var part = 0; part < 4; part++)
            {
                var (x, y) = from((at % width) + 0.25 + (part % 2 * 0.5) - (width / 2.0), (at / width) + 0.25 + (part / 2 * 0.5) - (height / 2.0));
                var (oldX, oldY) = ((int)Math.Floor(x + (picture.Width / 2.0)), (int)Math.Floor(y + (picture.Height / 2.0)));
                sum += oldX >= 0 && oldY >= 0 && oldX < picture.Width && oldY < picture.Height ? picture.Pixels[((oldY * picture.Width) + oldX) * 4] : 255;
            }

            pixels.AsSpan(at * 4, 4).Fill((byte)(sum / 4));
        }

        return new("look", pixels, width, height);
    }
}
