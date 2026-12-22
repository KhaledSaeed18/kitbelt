using System.IO.Compression;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Base64;

namespace Kitbelt.Tools.Tests;

public class Base64TextToolTests
{
    private const string Hello = "Hello, world!";
    private const string HelloBase64 = "SGVsbG8sIHdvcmxkIQ==";

    [Fact]
    public void Encodes_text()
    {
        var result = Run(Hello);

        Assert.Equal(HelloBase64, result.Text);
        Assert.Equal("Encoded", result.Note);
    }

    [Fact]
    public void Decodes_base64_by_itself()
    {
        var result = Run(HelloBase64);

        Assert.Equal(Hello, result.Text);
        Assert.Equal("Decoded", result.Note);
    }

    [Theory]
    [InlineData("SGVsbG8sIHdvcmxkIQ")]
    [InlineData("  SGVsbG8sIHdvcmxkIQ==\n")]
    [InlineData("\"SGVsbG8sIHdvcmxkIQ==\",")]
    [InlineData("'SGVsbG8sIHdvcmxkIQ=='")]
    [InlineData("SGVsbG8s\nIHdvcmxk\r\nIQ==")]
    public void Decodes_base64_as_it_is_often_copied(string text) => Assert.Equal(Hello, Run(text).Text);

    [Fact]
    public void Decodes_both_alphabets()
    {
        Assert.Equal("??>", Run("Pz8+", way: "Decode").Text);
        Assert.Equal("??>", Run("Pz8-", way: "Decode").Text);
        Assert.Equal("<<<???>>>", Run("PDw8Pz8_Pj4-").Text);
    }

    [Theory]
    [InlineData("Grüße aus Köln 👋")]
    [InlineData("مرحبا بالعالم")]
    [InlineData("line one\nline two\n\ttabbed")]
    [InlineData("{\"name\": \"kitbelt\", \"tools\": 72}")]
    public void Comes_back_the_same(string text) => Assert.Equal(text, Run(Run(text).Text).Text);

    [Theory]
    [InlineData("hello")]
    [InlineData("Test")]
    [InlineData("abcd")]
    [InlineData("admin")]
    [InlineData("password")]
    [InlineData("1234")]
    [InlineData("12345678")]
    [InlineData("Hi")]
    [InlineData("hello world")]
    [InlineData("user_name")]
    [InlineData("kitbelt")]
    [InlineData("localhost")]
    public void Takes_a_word_as_text_to_encode(string text) => Assert.Equal("Encoded", Run(text).Note);

    [Fact]
    public void Takes_almost_no_random_word_for_base64()
    {
        var random = new Random(7);
        var letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var decoded = 0;

        for (var word = 0; word < 100_000; word++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(4, 16)).Select(_ => letters[random.Next(letters.Length)]));

            decoded += Run(text).Note == "Encoded" ? 0 : 1;
        }

        Assert.InRange(decoded, 0, 10);
    }

    [Fact]
    public void Can_be_told_which_way_to_go()
    {
        Assert.Equal("U0drPQ==", Run("SGk=", way: "Encode").Text);
        Assert.Equal("Hi", Run("SGk", way: "Decode").Text);
    }

    [Fact]
    public void Encodes_for_web_addresses_without_the_equals_signs()
    {
        Assert.Equal("Pz8+", Run("??>").Text);
        Assert.Equal("Pz8-", Run("??>", alphabet: "For web addresses, with - and _").Text);
        Assert.Equal("SGk", Run("Hi", alphabet: "For web addresses, with - and _").Text);
    }

    [Fact]
    public void Reads_what_powershell_encodes()
    {
        var command = Convert.ToBase64String(Encoding.Unicode.GetBytes("Get-ChildItem -Force"));
        var result = Run(command);

        Assert.Equal("Get-ChildItem -Force", result.Text);
        Assert.Equal("Decoded, UTF-16 text", result.Note);
    }

    [Fact]
    public void Leaves_out_the_mark_at_the_start()
    {
        Assert.Equal(Hello, Run(Convert.ToBase64String(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Hello)).ToArray())).Text);
        Assert.Equal(Hello, Run(Convert.ToBase64String(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Hello)).ToArray())).Text);
    }

    [Fact]
    public void Packs_with_gzip_and_unpacks_by_itself()
    {
        var text = string.Concat(Enumerable.Repeat("Kitbelt keeps your tools in one place. ", 50));
        var packed = Run(text, packing: "Pack before encoding");
        var bytes = Convert.FromBase64String(packed.Text);

        Assert.Equal("Packed, then encoded", packed.Note);
        Assert.True(packed.Text.Length < text.Length / 4);
        Assert.Equal(text, Unpack(bytes));

        var unpacked = Run(packed.Text);

        Assert.Equal(text, unpacked.Text);
        Assert.Equal("Decoded and unpacked", unpacked.Note);
    }

    [Fact]
    public void Unpacks_what_other_programs_packed()
    {
        using var packed = new MemoryStream();

        using (var gzip = new GZipStream(packed, CompressionLevel.Fastest))
        {
            gzip.Write("{\"ok\":true}"u8);
        }

        Assert.Equal("{\"ok\":true}", Run(Convert.ToBase64String(packed.ToArray())).Text);
    }

    [Fact]
    public void Unpacks_gzip_with_several_parts()
    {
        var parts = (byte[])[.. Pack("one, "u8.ToArray()), .. Pack("two, "u8.ToArray()), .. Pack("three"u8.ToArray())];

        Assert.Equal("one, two, three", Run(Convert.ToBase64String(parts)).Text);
        Assert.Equal("one", Run(Convert.ToBase64String([.. Pack("one"u8.ToArray()), .. Pack([])])).Text);
        Assert.Equal("This is GZip, but it is cut off or broken.", Run(Convert.ToBase64String(parts[..^10])).Problem?.Message);
    }

    [Fact]
    public void Reads_text_with_the_colors_of_a_terminal()
    {
        const string text = "\e[31mred\e[0m";

        Assert.Equal(text, Run(Convert.ToBase64String(Encoding.UTF8.GetBytes(text))).Text);
        Assert.Null(TextBytes.Read([0x1B, 0x01]));
        Assert.Null(TextBytes.Read([0x1B]));
    }

    [Fact]
    public void Explains_gzip_that_is_cut_off()
    {
        var packed = Convert.FromBase64String(Run("Some text that gets packed and then cut off", packing: "Pack before encoding").Text);

        Assert.Equal(
            "This is GZip, but it is cut off or broken.",
            Run(Convert.ToBase64String(packed[..^10])).Problem?.Message);
    }

    [Fact]
    public void Refuses_to_unpack_too_much()
    {
        var packed = Convert.ToBase64String(Pack(new byte[GZip.MaxUnpacked + 1]));

        Assert.Equal("Unpacked, this would be more than 64 MB.", Run(packed).Problem?.Message);
    }

    [Fact]
    public void Says_what_a_picture_is()
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];

        var problem = Run(Convert.ToBase64String(png)).Problem;

        Assert.Equal("This is a PNG image, not text.", problem?.Message);
        Assert.True(problem?.IsAboutAll);
    }

    [Fact]
    public void Says_when_decoded_bytes_are_not_text()
    {
        byte[] bytes = [0, 1, 2, 3, 200, 201, 202];

        Assert.Equal("This is 7 bytes of something other than text.", Run(Convert.ToBase64String(bytes), way: "Decode").Problem?.Message);
        Assert.Equal("Encoded", Run(Convert.ToBase64String(bytes)).Note);
    }

    [Theory]
    [InlineData("SGV*sbG8", "Base64 can't contain *.", 3)]
    [InlineData("SGk=SGk=", "An = can only be at the end.", 3)]
    [InlineData("SGVsb", "The last letter is one too many, or the one after it is missing.", 4)]
    [InlineData("SGk\u0001", "Base64 can't contain the invisible character U+0001.", 3)]
    [InlineData("\"SGk", "Base64 can't contain a quote (\").", 0)]
    public void Points_at_the_mistake_when_told_to_decode(string text, string message, int position)
    {
        var problem = Run(text, way: "Decode").Problem;

        Assert.Equal(message, problem?.Message);
        Assert.Equal(position, problem?.Position);
        Assert.False(problem?.IsAboutAll);
    }

    [Fact]
    public void Gives_nothing_for_nothing()
    {
        Assert.Equal("", Run("").Text);
        Assert.Equal("", Run("  \n").Text);
        Assert.Null(Run("  \n").Problem);
    }

    [Fact]
    public void Encodes_spaces_when_asked_to() => Assert.Equal("ICA=", Run("  ", way: "Encode").Text);

    [Theory]
    [InlineData("data:text/plain;base64,SGVsbG8sIHdvcmxkIQ==")]
    [InlineData("data:;base64,SGVsbG8sIHdvcmxkIQ")]
    [InlineData("DATA:text/plain;charset=utf-8;BASE64,SGVsbG8sIHdvcmxkIQ==")]
    public void Decodes_the_address_of_a_small_file(string address) => Assert.Equal(Hello, Run(address).Text);

    private static TextResult Run(
        string text,
        string way = "Decide by itself",
        string alphabet = "Standard, with + and /",
        string packing = "Don't pack") =>
        Base64TextTool.Tool.Run(new TextInput(text, "", new Dictionary<string, string>
        {
            ["way"] = way,
            ["alphabet"] = alphabet,
            ["packing"] = packing,
        }));

    private static byte[] Pack(byte[] bytes) => GZip.Pack(bytes);

    private static string Unpack(byte[] bytes) => Encoding.UTF8.GetString(GZip.Unpack(bytes));
}
