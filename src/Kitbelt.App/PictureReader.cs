using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Kitbelt;

/// <summary>Why an image can't be used, in words for the user.</summary>
internal sealed class PictureException(string message) : Exception(message);

/// <summary>Reads images from files, from the clipboard, and from what is dropped on a page.</summary>
internal static class PictureReader
{
    /// <summary>
    /// What to offer. Windows only reads WebP, HEIC and AVIF when their extensions are installed, as on most PCs.
    /// </summary>
    public static IReadOnlyList<string> Endings { get; } =
        [".png", ".jpg", ".jpeg", ".webp", ".heic", ".heif", ".avif", ".gif", ".bmp", ".tif", ".tiff"];

    public static bool CanRead(DataPackageView data) =>
        data.Contains(StandardDataFormats.StorageItems) || data.Contains(StandardDataFormats.Bitmap);

    /// <summary>Reads what was copied.</summary>
    public static async Task<Picture?> Paste() =>
        await ClipboardTurn.Wait() ? await Read(Clipboard.GetContent(), "Pasted image") : throw InUse();

    /// <param name="name">What to call it when it isn't a file.</param>
    public static async Task<Picture?> Read(DataPackageView data, string name)
    {
        try
        {
            // A file first, because apps that copy one often add a small picture of it.
            if (data.Contains(StandardDataFormats.StorageItems)
                && (await data.GetStorageItemsAsync()).OfType<StorageFile>().FirstOrDefault() is { } file)
            {
                return await Open(file.Path);
            }

            if (data.Contains(StandardDataFormats.Bitmap))
            {
                using var stream = await (await data.GetBitmapAsync()).OpenReadAsync();
                return await Read(stream, name);
            }
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            throw InUse();
        }

        throw new PictureException("There is no image to paste. Copy one, or an image file, first.");
    }

    private static PictureException InUse() => new("Another app is using it right now. Try again.");

    public static async Task<Picture> Open(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            using var stream = file.AsRandomAccessStream();
            var picture = await Read(stream, Path.GetFileName(path));
            return picture with { Folder = Path.GetDirectoryName(path), FileSize = file.Length };
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new PictureException($"The file can't be opened. {problem.Message}");
        }
    }

    public static async Task<Picture> Read(byte[] file, string name)
    {
        using var data = new MemoryStream(file);
        using var stream = data.AsRandomAccessStream();
        return await Read(stream, name);
    }

    private static async Task<Picture> Read(IRandomAccessStream stream, string name)
    {
        try
        {
            var decoder = await BitmapDecoder.CreateAsync(stream);

            if ((long)decoder.PixelWidth * decoder.PixelHeight > Picture.MostPixels)
            {
                throw new PictureException($"{name} is too large. It can have up to 50 million pixels.");
            }

            // Photos can lie on their side, and only a note in the file says so.
            var pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);

            return new(name, pixels.DetachPixelData(), (int)decoder.OrientedPixelWidth, (int)decoder.OrientedPixelHeight);
        }
        catch (Exception problem) when (problem is not PictureException)
        {
            // Windows has many errors for this, and none of them says more.
            throw new PictureException($"Windows can't read {name} as an image.");
        }
    }
}
