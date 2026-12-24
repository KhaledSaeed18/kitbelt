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

    /// <summary>
    /// The same image in another size. Every new pixel is the mix of the old ones it covers, so thin lines
    /// don't disappear.
    /// </summary>
    public Picture Resize(double factor)
    {
        var width = Math.Max(1, (int)Math.Round(Width * factor));
        var height = Math.Max(1, (int)Math.Round(Height * factor));

        if ((width, height) == (Width, Height))
        {
            return this;
        }

        var columns = Covered(Width, width);
        var rows = Covered(Height, height);
        var pixels = new byte[width * height * Bytes];

        Parallel.For(0, height, y =>
        {
            Span<double> sum = stackalloc double[Bytes];

            for (var x = 0; x < width; x++)
            {
                sum.Clear();

                foreach (var (row, down) in rows[y])
                {
                    foreach (var (column, along) in columns[x])
                    {
                        var from = ((row * Width) + column) * Bytes;

                        for (var part = 0; part < Bytes; part++)
                        {
                            sum[part] += Pixels[from + part] * down * along;
                        }
                    }
                }

                for (var part = 0; part < Bytes; part++)
                {
                    pixels[(((y * width) + x) * Bytes) + part] = (byte)Math.Round(sum[part]);
                }
            }
        });

        return this with { Pixels = pixels, Width = width, Height = height };
    }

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
