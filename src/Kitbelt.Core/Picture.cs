namespace Kitbelt.Core;

/// <summary>An image in memory.</summary>
/// <param name="Name">What to call it, such as the name of its file.</param>
/// <param name="Pixels">
/// Line after line, with one byte for each of blue, green, red and how solid it is. The colors are already
/// darker where it is see-through.
/// </param>
public sealed record Picture(string Name, byte[] Pixels, int Width, int Height)
{
    private const int Bytes = 4;

    /// <summary>The most pixels an image can have. Each one takes four bytes, and is there more than once.</summary>
    public const int MostPixels = 50_000_000;

    /// <summary>Where its file is. Null when it isn't from one.</summary>
    public string? Folder { get; init; }

    /// <summary>How many bytes its file has. Null when it isn't from one.</summary>
    public long? FileSize { get; init; }

    /// <summary>Whether any part of it lets something through.</summary>
    public bool IsSeeThrough
    {
        get
        {
            for (var at = Bytes - 1; at < Pixels.Length; at += Bytes)
            {
                if (Pixels[at] < byte.MaxValue)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// The same image in another size. Every new pixel is the mix of the old ones it covers, so thin lines
    /// don't disappear, and edges stay sharp when it gets larger.
    /// </summary>
    public Picture Resize(double factor)
    {
        var width = Math.Max(1, (int)Math.Round(Width * factor));
        var height = Math.Max(1, (int)Math.Round(Height * factor));

        return (width, height) == (Width, Height) ? this : Mix(Covered(Width, width), Covered(Height, height));
    }

    /// <summary>The same, but smooth and without steps when it gets larger, as it should be for a photo.</summary>
    public Picture ResizeSmoothly(int width, int height) =>
        (width, height) == (Width, Height)
            ? this
            : Mix(
                width > Width ? Between(Width, width) : Covered(Width, width),
                height > Height ? Between(Height, height) : Covered(Height, height));

    /// <summary>The same image on white, for files that can't keep what is see-through.</summary>
    public Picture OnWhite()
    {
        var pixels = new byte[Pixels.Length];

        for (var at = 0; at < pixels.Length; at += Bytes)
        {
            var missing = byte.MaxValue - Pixels[at + 3];
            pixels[at] = (byte)(Pixels[at] + missing);
            pixels[at + 1] = (byte)(Pixels[at + 1] + missing);
            pixels[at + 2] = (byte)(Pixels[at + 2] + missing);
            pixels[at + 3] = byte.MaxValue;
        }

        return this with { Pixels = pixels };
    }

    /// <param name="columns">For every new column, the old ones it is made of and how much each one counts.</param>
    private Picture Mix((int At, double Part)[][] columns, (int At, double Part)[][] rows)
    {
        var (width, height) = (columns.Length, rows.Length);
        var pixels = new byte[width * height * Bytes];

        Parallel.For(0, height, () => new double[Width * Bytes], (y, _, line) =>
        {
            // First the old lines become one, and then its columns are mixed. Both at once would take much longer.
            Array.Clear(line);

            foreach (var (row, down) in rows[y])
            {
                var from = Pixels.AsSpan(row * Width * Bytes, Width * Bytes);

                for (var at = 0; at < from.Length; at++)
                {
                    line[at] += from[at] * down;
                }
            }

            for (var x = 0; x < width; x++)
            {
                double blue = 0, green = 0, red = 0, solid = 0;

                foreach (var (column, along) in columns[x])
                {
                    var from = column * Bytes;
                    blue += line[from] * along;
                    green += line[from + 1] * along;
                    red += line[from + 2] * along;
                    solid += line[from + 3] * along;
                }

                // A smooth edge can go a little too far, and no color is brighter than its pixel is solid.
                var to = ((y * width) + x) * Bytes;
                var most = Math.Round(Math.Clamp(solid, 0, byte.MaxValue));
                pixels[to] = (byte)Math.Clamp(Math.Round(blue), 0, most);
                pixels[to + 1] = (byte)Math.Clamp(Math.Round(green), 0, most);
                pixels[to + 2] = (byte)Math.Clamp(Math.Round(red), 0, most);
                pixels[to + 3] = (byte)most;
            }

            return line;
        }, _ => { });

        return this with { Pixels = pixels, Width = width, Height = height };
    }

    /// <summary>
    /// For every new line, the four old ones around it, on a curve that goes through all of them (Catmull-Rom).
    /// </summary>
    private static (int At, double Part)[][] Between(int before, int now) =>
    [
        .. Enumerable.Range(0, now).Select(at =>
        {
            var place = ((at + 0.5) * before / now) - 0.5;
            var first = (int)Math.Floor(place);
            var t = place - first;

            return new[]
            {
                (Inside(first - 1), t * ((t * (2 - t)) - 1) / 2),
                (Inside(first), ((t * t * ((3 * t) - 5)) + 2) / 2),
                (Inside(first + 1), t * ((t * (4 - (3 * t))) + 1) / 2),
                (Inside(first + 2), t * t * (t - 1) / 2),
            };

            int Inside(int old) => Math.Clamp(old, 0, before - 1);
        }),
    ];

    /// <summary>For every new line, the old ones it covers and how much of it each one fills.</summary>
    private static (int At, double Part)[][] Covered(int before, int now)
    {
        var step = (double)before / now;

        return
        [
            .. Enumerable.Range(0, now).Select(at =>
            {
                var (start, end) = (at * step, (at + 1) * step);
                var first = (int)start;
                var last = Math.Min((int)Math.Ceiling(end), before);

                return Enumerable.Range(first, last - first)
                    .Select(old => (old, Part: (Math.Min(old + 1, end) - Math.Max(old, start)) / step))
                    .Where(entry => entry.Part > 0)
                    .ToArray();
            }),
        ];
    }
}
