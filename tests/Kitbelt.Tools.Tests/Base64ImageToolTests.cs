using Kitbelt.Core;
using Kitbelt.Tools.Base64;

namespace Kitbelt.Tools.Tests;

public sealed class Base64ImageToolTests : IDisposable
{
    // One clear pixel.
    private const string Gif = "R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7";
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-image-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("An address", "data:image/gif;base64," + Gif)]
    [InlineData("Only", Gif)]
    [InlineData("HTML", "<img src=\"data:image/gif;base64," + Gif + "\" alt=\"\">")]
    [InlineData("CSS", "url(\"data:image/gif;base64," + Gif + "\")")]
    [InlineData("Markdown", "![](data:image/gif;base64," + Gif + ")")]
    public void Writes_an_image_and_reads_it_again(string way, string expected)
    {
        // The name says something else, and only what is in it counts.
        var path = Path.Combine(_folder, "dot.png");
        File.WriteAllBytes(path, Convert.FromBase64String(Gif));
        var written = Base64ImageTool.Tool.With($"\"{path}\"", ("as", way));

        Assert.Equal(expected, written.Text);
        Assert.Equal("GIF, 42 bytes", written.Note);

        var read = Base64ImageTool.Tool.With(written.Text);
        Assert.Equal(Gif, Convert.ToBase64String(read.PictureFile!.Bytes));
        Assert.Equal(".gif", read.PictureFile.Ending);
    }

    [Fact]
    public void Takes_an_SVG_as_text_and_gives_it_back()
    {
        var address = Base64ImageTool.Tool.With(Svg).Text;

        Assert.StartsWith("data:image/svg+xml;base64,", address);
        Assert.Equal(Svg, Base64ImageTool.Tool.With(address).Text);
        Assert.Equal(Svg, Base64ImageTool.Tool.With("url(\"data:image/svg+xml," + Uri.EscapeDataString(Svg) + "\")").Text);
        Assert.Equal(Svg, Base64ImageTool.Tool.With("data:image/svg+xml;charset=utf-8," + Uri.EscapeDataString(Svg)).Text);
    }

    [Theory]
    [InlineData("SGVsbG8gd29ybGQ=", "This is Base64, but not of an image. Base64 text can read it.")]
    [InlineData("JVBERi0xLjQK", "This is a PDF file, and not an image.")]
    public void Says_when_it_is_something_else(string text, string problem)
    {
        Assert.Equal(problem, Base64ImageTool.Tool.With(text).Problem?.Message);
    }

    [Fact]
    public void Points_at_a_mistake_inside_code()
    {
        const string start = "<img src=\"";
        var problem = Base64ImageTool.Tool.With(start + "data:image/gif;base64,R0l!GOD\">").Problem!;

        Assert.False(problem.IsAboutAll);
        Assert.Equal(start.Length + "data:image/gif;base64,R0l".Length, problem.Position);
    }

    [Fact]
    public void Says_when_a_file_is_no_image()
    {
        var path = Path.Combine(_folder, "notes.png");
        File.WriteAllText(path, "Hello");

        Assert.Equal("notes.png isn't an image that a web page can show.", Base64ImageTool.Tool.With(path).Problem?.Message);
        Assert.Equal(TextResult.Empty, Base64ImageTool.Tool.With(" "));
    }

    [Theory]
    [InlineData("89504E470D0A1A0A", "PNG")]
    [InlineData("FFD8FFE0", "JPEG")]
    [InlineData("524946460000000057454250", "WebP")]
    [InlineData("0000001C6674797061766966", "AVIF")]
    [InlineData("000001000100", "ICO")]
    [InlineData("424D3600000000000000", "BMP")]
    [InlineData("000001BA2100", null)]
    [InlineData("", null)]
    public void Knows_the_kinds_by_their_start(string hex, string? name) =>
        Assert.Equal(name, ImageKind.Of(Convert.FromHexString(hex))?.Name);

    [Fact]
    public void Takes_the_bytes_of_a_command()
    {
        Assert.Equal("data:image/gif;base64," + Gif, Run(Convert.FromBase64String(Gif)).Text);
        Assert.Equal("GIF, 42 bytes", Run(System.Text.Encoding.ASCII.GetBytes(Gif)).Text);

        static TextResult Run(byte[] bytes) => Base64ImageTool.Tool.Run(new(
            "", "", Base64ImageTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0])) { Data = new MemoryStream(bytes) });
    }
}
