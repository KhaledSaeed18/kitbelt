using Kitbelt.Core;
using Kitbelt.Tools.Images;

namespace Kitbelt.Tools.Tests;

public class ImageToolTests
{
    private static readonly byte[] Solid = [.. Enumerable.Repeat((byte)255, 4 * 2 * 4)];

    private static PicturePlan Make(string name, byte[]? pixels = null, int width = 4, string? format = null, string? quality = null)
    {
        var options = ImageTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);
        options["format"] = format ?? options["format"];
        options["quality"] = quality ?? options["quality"];
        return ImageTool.Tool.Make(new(name, pixels ?? Solid, 4, 2), new(width, width / 2), options);
    }

    [Theory]
    [InlineData("a photo.JPG", null, "a photo.jpg", PictureFormat.Jpeg)]
    [InlineData("a.b.jpeg", null, "a.b.jpg", PictureFormat.Jpeg)]
    [InlineData("logo.webp", null, "logo.png", PictureFormat.Png)]
    [InlineData("Pasted image", null, "Pasted image.png", PictureFormat.Png)]
    [InlineData("photo.jpg", "PNG", "photo.png", PictureFormat.Png)]
    [InlineData("logo.png", "JPEG", "logo.jpg", PictureFormat.Jpeg)]
    public void Keeps_the_format_unless_another_one_is_chosen(string name, string? format, string file, PictureFormat expected)
    {
        var plan = Make(name, format: format);

        Assert.Equal((file, expected), (plan.Name, plan.Format));
        Assert.Null(plan.Note);
    }

    [Fact]
    public void Another_size_gets_another_name()
    {
        var plan = Make("logo.png", width: 2);

        Assert.Equal(("logo 2x1.png", 2, 1), (plan.Name, plan.Picture.Width, plan.Picture.Height));
    }

    [Fact]
    public void Clear_parts_stay_clear_in_png_and_get_white_in_jpeg()
    {
        var clear = new byte[4 * 2 * 4];

        Assert.True(Make("logo.png", clear).Picture.IsSeeThrough);
        var jpeg = Make("logo.png", clear, format: "JPEG");
        Assert.Equal(Solid, jpeg.Picture.Pixels);
        Assert.Contains("white", jpeg.Note);
    }

    [Fact]
    public void Every_quality_can_be_used() =>
        Assert.All(ImageTool.Tool.Options.Single(option => option.Id == "quality").Choices, choice =>
            Assert.InRange(Make("a.jpg", quality: choice).Quality, 0.4, 1));
}
