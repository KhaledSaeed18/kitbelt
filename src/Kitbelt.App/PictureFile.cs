using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Kitbelt.Native;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Kitbelt;

/// <summary>Writes pictures, and takes them to other programs.</summary>
internal static class PictureFile
{
    /// <summary>Copies it as PNG, which keeps every pixel. False when another app doesn't let go of the clipboard.</summary>
    public static async Task<bool> TryCopy(Screenshot screenshot)
    {
        using var picture = await Write(screenshot);
        return await TryCopy(picture);
    }

    public static async Task<bool> TryCopy(IRandomAccessStream picture)
    {
        var copy = new DataPackage();
        copy.SetBitmap(RandomAccessStreamReference.CreateFromStream(picture));
        return await ClipboardTurn.TrySet(copy);
    }

    public static async Task Save(Screenshot screenshot, string path)
    {
        using var picture = await Write(screenshot);
        await Save(picture, path);
    }

    public static async Task Save(IRandomAccessStream picture, string path)
    {
        // Without a full disk or a lost connection, nobody notices. With one, the file that was there stays.
        var unfinished = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await using (var file = File.Create(unfinished))
            {
                await picture.AsStreamForRead().CopyToAsync(file);
            }

            File.Move(unfinished, path, overwrite: true);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    /// <summary>What the file will be, byte for byte. Nothing the old one said about the place or the camera is in it.</summary>
    public static async Task<InMemoryRandomAccessStream> Write(PicturePlan plan)
    {
        const double dotsPerInch = 96;
        var stream = new InMemoryRandomAccessStream();
        var encoder = plan.Format == PictureFormat.Jpeg
            ? await BitmapEncoder.CreateAsync(
                BitmapEncoder.JpegEncoderId, stream,
                new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue((float)plan.Quality, PropertyType.Single) } })
            : await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        var picture = plan.Picture;

        // Without anything see-through, the file doesn't need to say so for every pixel.
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8, picture.IsSeeThrough ? BitmapAlphaMode.Premultiplied : BitmapAlphaMode.Ignore,
            (uint)picture.Width, (uint)picture.Height, dotsPerInch, dotsPerInch, picture.Pixels);
        await encoder.FlushAsync();
        stream.Seek(0);

        return stream;
    }

    /// <summary>Writes all files into a new folder. When one of them fails, the folder goes away again.</summary>
    /// <returns>The new folder. It never is one that was there before.</returns>
    public static async Task<string> Save(PictureSet set, string parent)
    {
        var folder = Path.Combine(parent, set.Name);

        for (var next = 2; Path.Exists(folder); next++)
        {
            folder = Path.Combine(parent, $"{set.Name} {next}");
        }

        try
        {
            foreach (var file in set.Files)
            {
                var path = Path.Combine(folder, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllBytesAsync(path, await Write(file));
            }
        }
        catch when (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }

        return folder;
    }

    private static async Task<byte[]> Write(PictureSetFile file)
    {
        if (file.Text is { } text)
        {
            return System.Text.Encoding.UTF8.GetBytes(text);
        }

        var pictures = new List<byte[]>();

        foreach (var picture in file.Pictures)
        {
            pictures.Add(file.IsIcon && !IconFile.IsPng(picture) ? IconFile.Entry(picture) : await Png(picture));
        }

        return file.IsIcon ? IconFile.Write(file.Pictures, pictures) : pictures[0];
    }

    private static async Task<byte[]> Png(Picture picture)
    {
        using var stream = await Write(new PicturePlan(picture, PictureFormat.Png, 1, picture.Name));
        var bytes = new byte[stream.Size];
        await stream.AsStreamForRead().ReadExactlyAsync(bytes);
        return bytes;
    }

    private static async Task<InMemoryRandomAccessStream> Write(Screenshot screenshot)
    {
        const double dotsPerInch = 96;
        var pixels = screenshot.Draw(NumberPainter.Draw);
        var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);

        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)screenshot.Width, (uint)screenshot.Height,
            dotsPerInch * screenshot.Scale, dotsPerInch * screenshot.Scale, pixels);
        await encoder.FlushAsync();
        stream.Seek(0);

        return stream;
    }
}
