namespace Kitbelt.Core;

/// <summary>Makes a small picture larger, so that Windows can recognize the text in it.</summary>
public static class PixelScaler
{
    /// <param name="pixels">Line after line, with one byte for each of blue, green and red, and one that isn't used.</param>
    /// <param name="edge">How many pixels of the first color go around it. Letters at the very edge aren't recognized.</param>
    public static byte[] Enlarge(byte[] pixels, int width, int height, int factor, int edge)
    {
        const int bytes = 4;
        var line = ((width * factor) + (2 * edge)) * bytes;
        var result = new byte[line * ((height * factor) + (2 * edge))];

        for (var at = 0; at < result.Length; at += bytes)
        {
            pixels.AsSpan(0, bytes).CopyTo(result.AsSpan(at));
        }

        Parallel.For(0, height * factor, row =>
        {
            var (top, bottom, down) = Between(row, height);
            var to = ((row + edge) * line) + (edge * bytes);

            for (var column = 0; column < width * factor; column++)
            {
                var (left, right, along) = Between(column, width);

                for (var part = 0; part < bytes; part++)
                {
                    var above = Mix(At(left, top, part), At(right, top, part), along);
                    var below = Mix(At(left, bottom, part), At(right, bottom, part), along);
                    result[to++] = (byte)(Mix(above, below, down) + 0.5f);
                }
            }
        });

        return result;

        int At(int x, int y, int part) => pixels[(((y * width) + x) * bytes) + part];

        // The two old pixels that a new one lies between, and how close it is to the second.
        (int First, int Second, float Part) Between(int at, int size)
        {
            var place = Math.Clamp(((at + 0.5f) / factor) - 0.5f, 0, size - 1);
            var first = (int)place;
            return (first, Math.Min(first + 1, size - 1), place - first);
        }

        static float Mix(float one, float other, float part) => one + ((other - one) * part);
    }
}
