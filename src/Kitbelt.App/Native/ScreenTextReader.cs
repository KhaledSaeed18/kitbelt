using System.Runtime.InteropServices.WindowsRuntime;
using Kitbelt.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Kitbelt.Native;

/// <summary>Reads the text in a picture with the text recognition of Windows. It works offline.</summary>
internal static class ScreenTextReader
{
    // Small letters are read without mistakes only when they are larger than on the screen.
    private const int BestFactor = 3;
    private const int Edge = 24;
    private const long MostPixels = 40_000_000;

    /// <param name="pixels">Line after line, with four bytes for each.</param>
    /// <returns>Null when Windows can't read any language of the user.</returns>
    public static async Task<IReadOnlyList<ScreenLine>?> Read(byte[] pixels, int width, int height)
    {
        if (OcrEngine.TryCreateFromUserProfileLanguages() is not { } engine)
        {
            return null;
        }

        var factor = BestFactor;

        while (factor > 1 && (Math.Max(width, height) * factor + (2 * Edge) > OcrEngine.MaxImageDimension
            || (long)width * factor * height * factor > MostPixels))
        {
            factor--;
        }

        var enlarged = await Task.Run(() => PixelScaler.Enlarge(pixels, width, height, factor, Edge));
        using var picture = SoftwareBitmap.CreateCopyFromBuffer(
            enlarged.AsBuffer(), BitmapPixelFormat.Bgra8,
            (width * factor) + (2 * Edge), (height * factor) + (2 * Edge), BitmapAlphaMode.Ignore);
        var found = await engine.RecognizeAsync(picture);

        return [.. found.Lines.Select(line => new ScreenLine([.. line.Words.Select(ToWord)]))];
    }

    private static ScreenWord ToWord(OcrWord word) =>
        new(word.Text, new(
            (int)word.BoundingRect.X, (int)word.BoundingRect.Y, (int)word.BoundingRect.Width, (int)word.BoundingRect.Height));
}
