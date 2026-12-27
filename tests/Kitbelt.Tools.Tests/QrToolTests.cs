using Kitbelt.Core;
using Kitbelt.Tools.Qr;

namespace Kitbelt.Tools.Tests;

public class QrToolTests
{
    private const string Wifi = "Wi-Fi";

    [Theory]
    [InlineData("https://example.com/path?q=1")]
    [InlineData("0")]
    [InlineData("12345678")]
    [InlineData("0012")]
    [InlineData("HELLO WORLD")]
    [InlineData("HTTPS://EXAMPLE.COM")]
    [InlineData("Grüße, 你好 🎉")]
    [InlineData("two\nlines")]
    public void Can_be_read_again(string text)
    {
        Assert.Equal(text, QrReader.Read(Make(text)).Text);
        Assert.Equal((text, QrLevel.High), Without(QrReader.Read(Make(text, ("repair", "Up to 30%")))));

        static (string, QrLevel) Without((string Text, int, QrLevel Level) read) => (read.Text, read.Level);
    }

    /// <summary>How many letters fit, from the table in the standard.</summary>
    [Theory]
    [InlineData(1, 17, 14, 11, 7)]
    [InlineData(5, 106, 84, 60, 44)]
    [InlineData(7, 154, 122, 86, 64)]
    [InlineData(10, 271, 213, 151, 119)]
    [InlineData(14, 458, 362, 258, 194)]
    [InlineData(22, 1003, 779, 565, 439)]
    [InlineData(32, 1952, 1538, 1112, 842)]
    [InlineData(36, 2431, 1911, 1351, 1051)]
    [InlineData(40, 2953, 2331, 1663, 1273)]
    public void Is_as_small_as_the_standard_allows(int version, params int[] letters)
    {
        foreach (var level in Enum.GetValues<QrLevel>())
        {
            var text = new string('a', letters[(int)level]);
            Assert.Equal(version, QrCode.Of(text, level)!.Version);
            Assert.NotEqual(version, QrCode.Of(text + "a", level)?.Version);
        }
    }

    [Theory]
    [InlineData(7, 150)]
    [InlineData(10, 260)]
    [InlineData(14, 450)]
    [InlineData(22, 1000)]
    [InlineData(32, 1950)]
    [InlineData(36, 2430)]
    [InlineData(40, 2900)]
    public void Can_be_read_again_when_it_is_large(int version, int letters)
    {
        var random = new Random(version);
        var text = string.Concat(Enumerable.Range(0, letters).Select(_ => (char)random.Next('a', 'z' + 1)));
        var read = QrReader.Read(Make(text, ("repair", "Up to 7%"), ("size", "2048")));

        Assert.Equal((text, version, QrLevel.Low), read);
    }

    /// <summary>The example in the standard: 01234567 in version 1, level M.</summary>
    [Fact]
    public void Writes_the_bytes_of_the_example_in_the_standard()
    {
        byte[] text = [0x10, 0x20, 0x0C, 0x56, 0x61, 0x80, 0xEC, 0x11, 0xEC, 0x11, 0xEC, 0x11, 0xEC, 0x11, 0xEC, 0x11];
        byte[] repair = [0xA5, 0x24, 0xD4, 0xC1, 0xED, 0x36, 0xC7, 0x87, 0x2C, 0x55];

        Assert.Equal(text, new QrText("01234567").Write(1, 16));
        Assert.Equal([.. text, .. repair], QrCorrection.Add(text, 1, QrLevel.Medium));
    }

    [Fact]
    public void Writes_capitals_in_pairs()
    {
        byte[] expected = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];
        Assert.Equal(expected, new QrText("HELLO WORLD").Write(1, 16));
        Assert.Equal([196, 35, 39, 119, 235, 215, 231, 226, 93, 23], QrCorrection.Add(expected, 1, QrLevel.Medium)[16..]);
    }

    [Theory]
    [InlineData("Home\nsecret", "WIFI:T:WPA;S:Home;P:secret;;")]
    [InlineData("Home", "WIFI:T:nopass;S:Home;;")]
    [InlineData("Home\r\n", "WIFI:T:nopass;S:Home;;")]
    [InlineData("a;b\np:w\\,\"", "WIFI:T:WPA;S:a\\;b;P:p\\:w\\\\\\,\\\";;")]
    public void Writes_the_sign_in_of_a_wifi(string typed, string expected) =>
        Assert.Equal(expected, QrReader.Read(Make(typed, ("for", Wifi))).Text);

    [Fact]
    public void Has_the_size_that_was_chosen_and_squares_of_whole_pixels()
    {
        // 25 squares and 4 on each side make 33.
        Assert.Equal(33 * 15, Make("https://example.com").Width);
        Assert.Equal(33 * 62, Make("https://example.com", ("size", "2048")).Width);
        Assert.Equal("25 × 25", QrTool.Tool.With("https://example.com").Note);
    }

    [Fact]
    public void Draws_the_light_squares_for_a_terminal()
    {
        var lines = QrTool.Tool.With("1").Text.Split('\n');

        Assert.Equal(13, lines.Length);
        Assert.All(lines, line => Assert.Equal(25, line.Length));
        Assert.Equal(new string('█', 25), lines[0]);
        Assert.StartsWith("██ ▄▄▄▄▄ █", lines[1]);
        Assert.Equal(new string('▀', 25), lines[^1]);
    }

    [Fact]
    public void Says_when_it_is_too_long()
    {
        Assert.True(QrTool.Tool.With(new string('a', 2332)).Problem!.IsAboutAll);
        Assert.Null(QrTool.Tool.With(new string('a', 2331)).Problem);
        Assert.Equal(TextResult.Empty, QrTool.Tool.With("\n"));
    }

    private static Picture Make(string text, params (string Id, string Choice)[] options) =>
        QrTool.Tool.With(text, options).Picture!;
}
