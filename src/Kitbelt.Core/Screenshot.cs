namespace Kitbelt.Core;

/// <summary>A part of the screen that was kept.</summary>
public sealed class Screenshot
{
    internal const int Bytes = 4;

    private readonly byte[] _pixels;

    /// <param name="pixels">Line after line, with one byte for each of blue, green and red, and one that isn't used.</param>
    /// <param name="scale">The display scaling where it was taken, 1 for 100%.</param>
    public Screenshot(byte[] pixels, int width, int height, double scale)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, width * height * Bytes);

        (Width, Height, Scale) = (width, height, scale);
        _pixels = [.. pixels];

        for (var at = Bytes - 1; at < _pixels.Length; at += Bytes)
        {
            // The screen leaves it empty, and other programs would see a picture that nobody can see.
            _pixels[at] = 255;
        }
    }

    public int Width { get; }

    public int Height { get; }

    public double Scale { get; }

    /// <summary>A new copy of the picture, in the same order as the pixels it was made from.</summary>
    public byte[] Draw() => [.. _pixels];
}
