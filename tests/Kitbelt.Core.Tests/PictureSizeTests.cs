namespace Kitbelt.Core.Tests;

public class PictureSizeTests
{
    private static readonly Picture Photo = new("photo.jpg", [], 4000, 3000);

    [Theory]
    [InlineData("2000", 2000, 1500)]
    [InlineData(" 640 px ", 640, 480)]
    [InlineData("50%", 2000, 1500)]
    [InlineData("12,5 %", 500, 375)]
    [InlineData("200%", 8000, 6000)]
    [InlineData("1", 1, 1)]
    [InlineData("0.001%", 1, 1)]
    [InlineData("1,000", 1000, 750)]
    [InlineData("1.000", 1000, 750)]
    [InlineData("1 000 px", 1000, 750)]
    [InlineData("12.500%", 500, 375)]
    public void A_width_brings_its_height(string typed, int width, int height) =>
        Assert.Equal(new PictureSize(width, height), PictureSize.FromWidth(typed, Photo));

    [Theory]
    [InlineData("300", 400, 300)]
    [InlineData("10%", 400, 300)]
    public void A_height_brings_its_width(string typed, int width, int height) =>
        Assert.Equal(new PictureSize(width, height), PictureSize.FromHeight(typed, Photo));

    [Theory]
    [InlineData("")]
    [InlineData("%")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("1,00")]
    [InlineData("0,500")]
    [InlineData("1,0000")]
    [InlineData("1e3")]
    [InlineData("640x480")]
    [InlineData("wide")]
    public void Anything_else_is_no_size(string typed)
    {
        Assert.Null(PictureSize.FromWidth(typed, Photo));
        Assert.Null(PictureSize.FromHeight(typed, Photo));
    }

    [Theory]
    [InlineData("8000", false)]
    [InlineData("9000", true)]
    [InlineData("99999999999999999999", true)]
    public void Says_when_it_is_too_large(string typed, bool isTooLarge) =>
        Assert.Equal(isTooLarge, PictureSize.FromWidth(typed, Photo)?.IsTooLarge);
}
