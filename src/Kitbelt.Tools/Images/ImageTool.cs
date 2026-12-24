using Kitbelt.Core;

namespace Kitbelt.Tools.Images;

/// <summary>Makes a smaller or larger image, in the same or in another format.</summary>
public static class ImageTool
{
    private const string Same = "same as the image";
    private const string Png = "PNG";
    private const string Jpeg = "JPEG";

    public static PictureTool Tool { get; } = new()
    {
        Id = "image-convert",
        Name = "Convert and resize images",
        Description = "Change the format, size and compression",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uE7C5",
        OtherWords =
        [
            "png", "jpg", "jpeg", "webp", "heic", "resize image", "compress image", "scale image",
            "image converter", "shrink image", "resize photo", "photo", "optimize image", "reduce size", "gif",
            "bmp", "tiff", "avif", "exif", "remove metadata",
        ],
        Options =
        [
            new("format", "Format", Same, Png, Jpeg),
            new("quality", "JPEG quality", "80%", "100%", "90%", "70%", "60%", "40%"),
        ],
        Hint = "Open an image, paste one, or drop it here. It can be PNG, JPEG, WebP, HEIC, GIF, BMP or TIFF.",
        Make = Make,
    };

    private static PicturePlan Make(Picture picture, PictureSize size, IReadOnlyDictionary<string, string> chosen)
    {
        var isJpeg = chosen["format"] switch
        {
            Png => false,
            Jpeg => true,
            _ => Path.GetExtension(picture.Name).ToLowerInvariant() is ".jpg" or ".jpeg",
        };
        var resized = picture.ResizeSmoothly(size.Width, size.Height);
        var losesClear = isJpeg && resized.IsSeeThrough;
        var quality = int.Parse(chosen["quality"].TrimEnd('%')) / 100.0;

        return new(
            losesClear ? resized.OnWhite() : resized,
            isJpeg ? PictureFormat.Jpeg : PictureFormat.Png, quality, NameOf(picture, size, isJpeg))
        {
            Note = losesClear ? "JPEG can't be see-through, so those parts are white now." : null,
        };
    }

    /// <summary>With the size in it when that is new, so the first image isn't replaced by accident.</summary>
    private static string NameOf(Picture picture, PictureSize size, bool isJpeg)
    {
        var name = Path.GetFileNameWithoutExtension(picture.Name);
        var isResized = (size.Width, size.Height) != (picture.Width, picture.Height);
        return $"{name}{(isResized ? $" {size.Width}x{size.Height}" : "")}{(isJpeg ? ".jpg" : ".png")}";
    }
}
