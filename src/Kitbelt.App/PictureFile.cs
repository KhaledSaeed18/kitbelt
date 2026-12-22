using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Kitbelt.Native;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Kitbelt;

/// <summary>Takes a screenshot to other programs, as PNG, which keeps every pixel as it is.</summary>
internal static class PictureFile
{
    /// <summary>Returns false when another app doesn't let go of the clipboard.</summary>
    public static async Task<bool> TryCopy(Screenshot screenshot)
    {
        using var picture = await Write(screenshot);
        var copy = new DataPackage();
        copy.SetBitmap(RandomAccessStreamReference.CreateFromStream(picture));
        return await ClipboardTurn.TrySet(copy);
    }

    public static async Task Save(Screenshot screenshot, string path)
    {
        using var picture = await Write(screenshot);
        await using var file = File.Create(path);
        await picture.AsStreamForRead().CopyToAsync(file);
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
