namespace Kitbelt.Core;

/// <summary>A part of the screen that was kept, with what the user draws on it.</summary>
public sealed class Screenshot
{
    internal const int Bytes = 4;

    private readonly byte[] _pixels;
    private readonly List<ScreenshotMark> _marks = [];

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

    public IReadOnlyList<ScreenshotMark> Marks => _marks;

    public void Add(ScreenshotMark mark) => _marks.Add(mark);

    /// <summary>Takes the last mark away.</summary>
    public void Undo()
    {
        if (_marks.Count > 0)
        {
            _marks.RemoveAt(_marks.Count - 1);
        }
    }

    /// <summary>A new copy of the picture with all marks, in the same order as the pixels it was made from.</summary>
    /// <param name="digits">Draws a number. See <see cref="MarkPainter"/>.</param>
    /// <param name="next">One that isn't added yet, while the user still draws it.</param>
    public byte[] Draw(Func<int, int, byte[]> digits, ScreenshotMark? next = null)
    {
        byte[] pixels = [.. _pixels];
        var painter = new MarkPainter(pixels, Width, Height, Scale, digits);
        var number = 0;

        // What is hidden comes first, so it never covers an arrow that points to it.
        foreach (var mark in _marks.Append(next).OfType<ScreenshotMark>().OrderBy(mark => mark is not HideMark))
        {
            painter.Draw(mark, mark is NumberMark ? ++number : 0);
        }

        return pixels;
    }
}
